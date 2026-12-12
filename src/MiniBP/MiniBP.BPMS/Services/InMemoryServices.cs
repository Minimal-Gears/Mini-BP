namespace MiniBP.BPMS.Abstractions;

public sealed class InMemoryWorkflowRegistry : IWorkflowRegistry
{
    private readonly Dictionary<string, WorkflowDefinition> _workflows = new(StringComparer.Ordinal);

    public void Register(WorkflowDefinition workflow) => _workflows[workflow.Name] = workflow;

    public WorkflowDefinition Get(string workflowName) =>
        _workflows.TryGetValue(workflowName, out var workflow)
            ? workflow
            : throw new InvalidOperationException($"Workflow '{workflowName}' is not registered.");

    public IReadOnlyCollection<WorkflowDefinition> GetAll() => _workflows.Values.ToArray();
}

public sealed class InMemoryRuntimeStore : IRuntimeStore, IRuntimeStoreSession
{
    public Dictionary<Guid, CaseInstance> Cases { get; } = [];
    public Dictionary<Guid, Duty> Duties { get; } = [];

    public Task<TResult> ExecuteAsync<TResult>(
        Func<IRuntimeStoreSession, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default) =>
        operation(this, cancellationToken);

    public Task<CaseInstance?> GetCaseAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Cases.TryGetValue(caseId, out var instance);
        return Task.FromResult(instance);
    }

    public Task<IReadOnlyCollection<CaseInstance>> GetCasesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyCollection<CaseInstance>>(Cases.Values.ToArray());
    }

    public Task<Duty?> GetDutyAsync(Guid dutyId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Duties.TryGetValue(dutyId, out var duty);
        return Task.FromResult(duty);
    }

    public Task<IReadOnlyCollection<Duty>> GetDutiesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyCollection<Duty>>(Duties.Values.ToArray());
    }

    public void Store(CaseInstance instance) => Cases[instance.Id] = instance;
    public void Store(Duty duty) => Duties[duty.Id] = duty;
}

public sealed class CaseService(
    IWorkflowRegistry workflowRegistry,
    IRuntimeStore store,
    IServiceProvider serviceProvider) : ICaseService
{
    public Task<CaseInstance> StartCaseAsync(StartCaseRequest request, CancellationToken cancellationToken = default) =>
        store.ExecuteAsync(async (session, token) => {
            var workflow = workflowRegistry.Get(request.WorkflowName);
            var startStep = workflow.GetStartStep();

            var instance = new CaseInstance {
                WorkflowName = workflow.Name,
                CurrentStep = startStep.Name,
                Status = CaseStatus.Draft
            };

            foreach (var pair in request.Parameters) {
                instance.FlowParameters[pair.Key] = pair.Value;
            }

            instance.Tracks.Add(new TrackEntry {
                Type = TrackType.CaseStarted,
                Message = $"Case started in workflow '{workflow.Name}'.",
                Data = new Dictionary<string, object?> {
                    ["workflow"] = workflow.Name,
                    ["startedBy"] = request.StartedByUserId
                }
            });

            session.Store(instance);
            var runtime = new WorkflowRuntime(workflowRegistry, serviceProvider);
            await runtime.AdvanceUntilWaitStateAsync(instance, session, request.StartedByUserId, token);
            session.Store(instance);
            return instance;
        }, cancellationToken);

    public Task<CaseInstance?> GetCaseAsync(Guid caseId, CancellationToken cancellationToken = default) =>
        store.ExecuteAsync((session, token) => session.GetCaseAsync(caseId, token), cancellationToken);

    public async Task<IReadOnlyCollection<CaseInstance>> GetCasesAsync(CancellationToken cancellationToken = default) =>
        await store.ExecuteAsync(async (session, token) =>
            (await session.GetCasesAsync(token)).OrderByDescending(item => item.CreatedAtUtc).ToArray(),
            cancellationToken);
}

public sealed class DutyService(
    IWorkflowRegistry workflowRegistry,
    IRuntimeStore store,
    IServiceProvider serviceProvider) : IDutyService
{
    public async Task<IReadOnlyCollection<Duty>> GetInboxAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        return await store.ExecuteAsync(async (session, token) =>
            (await session.GetDutiesAsync(token))
                .Where(duty => !duty.IsCompleted
                    && string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(duty => duty.Priority)
                .ThenBy(duty => duty.CreatedAtUtc)
                .ToArray(),
            cancellationToken);
    }

    public async Task<IReadOnlyCollection<Duty>> GetAllDutiesAsync(CancellationToken cancellationToken = default) =>
        await store.ExecuteAsync(async (session, token) =>
            (await session.GetDutiesAsync(token))
                .OrderByDescending(duty => duty.CreatedAtUtc)
                .ToArray(),
            cancellationToken);

    public Task<Duty?> GetDutyAsync(Guid dutyId, CancellationToken cancellationToken = default) =>
        store.ExecuteAsync((session, token) => session.GetDutyAsync(dutyId, token), cancellationToken);

    public Task<Duty> ClaimDutyAsync(Guid dutyId, string userId, CancellationToken cancellationToken = default) =>
        store.ExecuteAsync(async (session, token) => {
            var duty = await GetOpenDutyAsync(session, dutyId, token);

            if (!string.IsNullOrWhiteSpace(duty.Assignee) && !string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase)) {
                throw new InvalidOperationException($"Duty '{dutyId}' is already assigned to '{duty.Assignee}'.");
            }

            duty.Assignee = userId;
            var instance = await GetCaseOrThrowAsync(session, duty.CaseId, token);
            AddTrack(instance, TrackType.DutyClaimed, $"Duty '{duty.Title}' claimed by '{userId}'.", new Dictionary<string, object?> {
                ["dutyId"] = duty.Id,
                ["userId"] = userId
            });
            session.Store(duty);
            session.Store(instance);
            return duty;
        }, cancellationToken);

    public Task<Duty> CompleteDutyAsync(Guid dutyId, CompleteDutyRequest request, CancellationToken cancellationToken = default) =>
        store.ExecuteAsync(async (session, token) => {
            var duty = await GetOpenDutyAsync(session, dutyId, token);

            if (!string.IsNullOrWhiteSpace(duty.Assignee) && !string.Equals(duty.Assignee, request.CompletedByUserId, StringComparison.OrdinalIgnoreCase)) {
                throw new InvalidOperationException($"Duty '{dutyId}' is assigned to '{duty.Assignee}', not '{request.CompletedByUserId}'.");
            }

            if (duty.Assignee is null) {
                duty.Assignee = request.CompletedByUserId;
            }

            var instance = await GetCaseOrThrowAsync(session, duty.CaseId, token);
            if (request.Comment is { Length: > 0 }) {
                AddComment(session, duty, instance, request.CompletedByUserId, request.Comment);
            }

            foreach (var pair in request.Parameters) {
                instance.FlowParameters[pair.Key] = pair.Value;
                AddTrack(instance, TrackType.ParameterChanged, $"Parameter '{pair.Key}' changed.", new Dictionary<string, object?> {
                    ["name"] = pair.Key,
                    ["value"] = pair.Value
                });
            }

            duty.CompletedAtUtc = DateTimeOffset.UtcNow;
            AddTrack(instance, TrackType.DutyCompleted, $"Duty '{duty.Title}' completed by '{request.CompletedByUserId}'.", new Dictionary<string, object?> {
                ["dutyId"] = duty.Id,
                ["userId"] = request.CompletedByUserId
            });

            var runtime = new WorkflowRuntime(workflowRegistry, serviceProvider);
            await runtime.MovePastUserStepAsync(instance, duty, request, session, token);
            session.Store(instance);
            session.Store(duty);
            return duty;
        }, cancellationToken);

    public Task<DutyComment> AddCommentAsync(Guid dutyId, string userId, string text, CancellationToken cancellationToken = default) =>
        store.ExecuteAsync(async (session, token) => {
            var duty = await GetDutyOrThrowAsync(session, dutyId, token);
            var instance = await GetCaseOrThrowAsync(session, duty.CaseId, token);
            var comment = AddComment(session, duty, instance, userId, text);
            return comment;
        }, cancellationToken);

    private static async Task<Duty> GetOpenDutyAsync(IRuntimeStoreSession session, Guid dutyId, CancellationToken cancellationToken)
    {
        var duty = await GetDutyOrThrowAsync(session, dutyId, cancellationToken);
        if (duty.IsCompleted) {
            throw new InvalidOperationException($"Duty '{dutyId}' has already been completed.");
        }

        return duty;
    }

    private static async Task<Duty> GetDutyOrThrowAsync(IRuntimeStoreSession session, Guid dutyId, CancellationToken cancellationToken) =>
        await session.GetDutyAsync(dutyId, cancellationToken)
            ?? throw new InvalidOperationException($"Duty '{dutyId}' was not found.");

    private static async Task<CaseInstance> GetCaseOrThrowAsync(IRuntimeStoreSession session, Guid caseId, CancellationToken cancellationToken) =>
        await session.GetCaseAsync(caseId, cancellationToken)
            ?? throw new InvalidOperationException($"Case '{caseId}' was not found.");

    private static DutyComment AddComment(
        IRuntimeStoreSession session,
        Duty duty,
        CaseInstance instance,
        string userId,
        string text)
    {
        var comment = new DutyComment {
            AuthorUserId = userId,
            Text = text
        };

        duty.Comments.Add(comment);
        AddTrack(instance, TrackType.CommentAdded, $"Comment added by '{userId}'.", new Dictionary<string, object?> {
            ["dutyId"] = duty.Id,
            ["userId"] = userId
        });
        session.Store(duty);
        session.Store(instance);
        return comment;
    }

    private static void AddTrack(CaseInstance instance, TrackType type, string message, Dictionary<string, object?> data) =>
        instance.Tracks.Add(new TrackEntry {
            Type = type,
            Message = message,
            Data = data
        });
}

internal sealed class WorkflowRuntime(
    IWorkflowRegistry workflowRegistry,
    IServiceProvider serviceProvider)
{
    public async Task AdvanceUntilWaitStateAsync(
        CaseInstance instance,
        IRuntimeStoreSession session,
        string? actingUserId,
        CancellationToken cancellationToken)
    {
        while (instance.Status is not CaseStatus.Done and not CaseStatus.Cancelled and not CaseStatus.Paused) {
            var workflow = workflowRegistry.Get(instance.WorkflowName);
            var step = workflow.Steps[instance.CurrentStep];
            var context = new ExecutionContext {
                Case = instance,
                Workflow = workflow,
                Services = serviceProvider,
                CurrentStep = step.Name,
                ActingUserId = actingUserId
            };

            switch (step.Type) {
                case WorkflowStepType.Start:
                    await TransitionToNextAsync(instance, workflow, step, context, null, actingUserId, cancellationToken);
                    break;
                case WorkflowStepType.Service:
                    if (step.ServiceAction is not null) {
                        await step.ServiceAction(context, cancellationToken);
                    }

                    await TransitionToNextAsync(instance, workflow, step, context, null, actingUserId, cancellationToken);
                    break;
                case WorkflowStepType.Gateway:
                    await TransitionToNextAsync(instance, workflow, step, context, null, actingUserId, cancellationToken);
                    break;
                case WorkflowStepType.End:
                    instance.Status = CaseStatus.Done;
                    instance.CompletedAtUtc = DateTimeOffset.UtcNow;
                    instance.Tracks.Add(new TrackEntry {
                        Type = TrackType.CaseCompleted,
                        Message = $"Case completed at step '{step.Name}'."
                    });
                    return;
                case WorkflowStepType.User:
                    await EnsureDutyExistsAsync(instance, workflow, step, actingUserId, serviceProvider, session, cancellationToken);
                    instance.Status = CaseStatus.ToDo;
                    return;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }

    public async Task MovePastUserStepAsync(
        CaseInstance instance,
        Duty duty,
        CompleteDutyRequest request,
        IRuntimeStoreSession session,
        CancellationToken cancellationToken)
    {
        var workflow = workflowRegistry.Get(instance.WorkflowName);
        var step = workflow.Steps[instance.CurrentStep];
        var context = new ExecutionContext {
            Case = instance,
            Workflow = workflow,
            Services = serviceProvider,
            CurrentStep = step.Name,
            ActingUserId = request.CompletedByUserId
        };

        if (step.Hooks.BeforeDutyExecution is not null) {
            await step.Hooks.BeforeDutyExecution(context, cancellationToken);
        }

        if (step.Hooks.AfterDutyExecution is not null) {
            await step.Hooks.AfterDutyExecution(context, cancellationToken);
        }

        await TransitionToNextAsync(instance, workflow, step, context, request.TransitionName, request.CompletedByUserId, cancellationToken);
        await AdvanceUntilWaitStateAsync(instance, session, request.CompletedByUserId, cancellationToken);
    }

    private static async Task EnsureDutyExistsAsync(
        CaseInstance instance,
        WorkflowDefinition workflow,
        WorkflowStepDefinition step,
        string? actingUserId,
        IServiceProvider services,
        IRuntimeStoreSession session,
        CancellationToken cancellationToken)
    {
        var duties = await session.GetDutiesAsync(cancellationToken);
        var openDutyExists = duties.Any(duty =>
            duty.CaseId == instance.Id &&
            string.Equals(duty.StepName, step.Name, StringComparison.Ordinal) &&
            !duty.IsCompleted);

        if (openDutyExists) {
            return;
        }

        var assignee = step.AssignmentRule.ResolveAssignee(new AssignmentContext {
            Case = instance,
            Step = step,
            Services = services,
            ActingUserId = actingUserId
        });

        var duty = new Duty {
            CaseId = instance.Id,
            StepName = step.Name,
            Title = step.Title ?? step.Name,
            Assignee = assignee,
            Priority = step.Priority
        };

        session.Store(duty);
        instance.Tracks.Add(new TrackEntry {
            Type = TrackType.DutyCreated,
            Message = $"Duty '{duty.Title}' created.",
            Data = new Dictionary<string, object?> {
                ["dutyId"] = duty.Id,
                ["assignee"] = assignee
            }
        });
    }

    private async Task TransitionToNextAsync(
        CaseInstance instance,
        WorkflowDefinition workflow,
        WorkflowStepDefinition step,
        ExecutionContext context,
        string? transitionName,
        string? actingUserId,
        CancellationToken cancellationToken)
    {
        var transition = SelectTransition(workflow, step.Name, context, transitionName);
        if (transition is null) {
            throw new InvalidOperationException($"Step '{step.Name}' cannot transition to the next step.");
        }

        var transitionContext = new TransitionContext {
            Case = instance,
            Workflow = workflow,
            FromStep = transition.FromStep,
            ToStep = transition.ToStep,
            ActingUserId = actingUserId
        };

        if (workflow.Hooks.BeforeTransition is not null) {
            await workflow.Hooks.BeforeTransition(transitionContext, cancellationToken);
        }

        instance.CurrentStep = transition.ToStep;
        instance.Tracks.Add(new TrackEntry {
            Type = TrackType.StepChanged,
            Message = $"Moved from '{transition.FromStep}' to '{transition.ToStep}'.",
            Data = new Dictionary<string, object?> {
                ["fromStep"] = transition.FromStep,
                ["toStep"] = transition.ToStep,
                ["transitionName"] = transition.Name
            }
        });

        if (workflow.Hooks.AfterTransition is not null) {
            await workflow.Hooks.AfterTransition(transitionContext, cancellationToken);
        }
    }

    private static WorkflowTransitionDefinition? SelectTransition(
        WorkflowDefinition workflow,
        string currentStep,
        ExecutionContext context,
        string? transitionName)
    {
        var transitions = workflow.GetTransitionsFrom(currentStep);

        if (!string.IsNullOrWhiteSpace(transitionName)) {
            return transitions.SingleOrDefault(transition =>
                transition.IsManual &&
                string.Equals(transition.Name, transitionName, StringComparison.Ordinal));
        }

        var automaticTransitions = transitions.Where(transition => !transition.IsManual).ToArray();
        return automaticTransitions.FirstOrDefault(transition => transition.Condition?.Invoke(context) ?? true);
    }
}
