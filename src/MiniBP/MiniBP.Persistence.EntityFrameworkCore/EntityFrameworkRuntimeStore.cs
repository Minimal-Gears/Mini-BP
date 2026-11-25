using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniBP.BPMS.Abstractions;

namespace MiniBP.Persistence.EntityFrameworkCore;

internal sealed class EntityFrameworkRuntimeStore(MiniBpDbContext dbContext) : IRuntimeStore
{
    private readonly AsyncLocal<EntityFrameworkRuntimeSession?> _activeSession = new();

    public async Task<TResult> ExecuteAsync<TResult>(
        Func<IRuntimeStoreSession, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        if (_activeSession.Value is { } activeSession) {
            return await operation(activeSession, cancellationToken);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var session = new EntityFrameworkRuntimeSession(dbContext);
        _activeSession.Value = session;
        try {
            var result = await operation(session, cancellationToken);
            await session.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        finally {
            _activeSession.Value = null;
        }
    }
}

internal sealed class EntityFrameworkRuntimeSession(MiniBpDbContext dbContext) : IRuntimeStoreSession
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<Guid, CaseInstance> _cases = [];
    private readonly Dictionary<Guid, Duty> _duties = [];
    private readonly Dictionary<Guid, CaseEntity> _caseEntities = [];
    private readonly Dictionary<Guid, DutyEntity> _dutyEntities = [];
    private readonly Dictionary<Guid, CaseInstance> _dirtyCases = [];
    private readonly Dictionary<Guid, Duty> _dirtyDuties = [];

    public async Task<CaseInstance?> GetCaseAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        if (_cases.TryGetValue(caseId, out var cached)) {
            return cached;
        }

        var entity = await dbContext.Cases
            .Include(item => item.Parameters)
            .Include(item => item.Tracks)
            .AsSplitQuery()
            .SingleOrDefaultAsync(item => item.Id == caseId, cancellationToken);
        return entity is null ? null : CacheCase(entity);
    }

    public async Task<IReadOnlyCollection<CaseInstance>> GetCasesAsync(CancellationToken cancellationToken = default)
    {
        var entities = await dbContext.Cases
            .Include(item => item.Parameters)
            .Include(item => item.Tracks)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        var cases = entities.Select(CacheCase).ToDictionary(instance => instance.Id);
        foreach (var instance in _cases.Values) {
            cases[instance.Id] = instance;
        }

        return cases.Values.ToArray();
    }

    public async Task<Duty?> GetDutyAsync(Guid dutyId, CancellationToken cancellationToken = default)
    {
        if (_duties.TryGetValue(dutyId, out var cached)) {
            return cached;
        }

        var entity = await dbContext.Duties
            .Include(item => item.Comments)
            .SingleOrDefaultAsync(item => item.Id == dutyId, cancellationToken);
        return entity is null ? null : CacheDuty(entity);
    }

    public async Task<IReadOnlyCollection<Duty>> GetDutiesAsync(CancellationToken cancellationToken = default)
    {
        var entities = await dbContext.Duties
            .Include(item => item.Comments)
            .ToListAsync(cancellationToken);
        var duties = entities.Select(CacheDuty).ToDictionary(duty => duty.Id);
        foreach (var duty in _duties.Values) {
            duties[duty.Id] = duty;
        }

        return duties.Values.ToArray();
    }

    public void Store(CaseInstance instance)
    {
        _cases[instance.Id] = instance;
        _dirtyCases[instance.Id] = instance;
    }

    public void Store(Duty duty)
    {
        _duties[duty.Id] = duty;
        _dirtyDuties[duty.Id] = duty;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        foreach (var instance in _dirtyCases.Values) {
            var entity = await GetOrCreateCaseEntityAsync(instance.Id, cancellationToken);
            entity.WorkflowName = instance.WorkflowName;
            entity.CurrentStep = instance.CurrentStep;
            entity.Status = (int)instance.Status;
            entity.CreatedAtUtc = instance.CreatedAtUtc;
            entity.CompletedAtUtc = instance.CompletedAtUtc;

            SyncParameters(entity, instance);
            SyncTracks(entity, instance);
        }

        foreach (var duty in _dirtyDuties.Values) {
            var entity = await GetOrCreateDutyEntityAsync(duty.Id, cancellationToken);
            entity.CaseId = duty.CaseId;
            entity.StepName = duty.StepName;
            entity.Title = duty.Title;
            entity.Assignee = duty.Assignee;
            entity.Priority = duty.Priority;
            entity.CreatedAtUtc = duty.CreatedAtUtc;
            entity.CompletedAtUtc = duty.CompletedAtUtc;

            SyncComments(entity, duty);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private void SyncParameters(CaseEntity entity, CaseInstance instance)
    {
        var existing = entity.Parameters.ToDictionary(item => item.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var pair in instance.FlowParameters) {
            if (existing.Remove(pair.Key, out var parameter)) {
                parameter.ValueJson = JsonSerializer.Serialize(pair.Value, JsonOptions);
            }
            else {
                var newParameter = new CaseParameterEntity {
                    Id = Guid.NewGuid(),
                    CaseId = instance.Id,
                    Name = pair.Key,
                    ValueJson = JsonSerializer.Serialize(pair.Value, JsonOptions)
                };
                entity.Parameters.Add(newParameter);
                dbContext.CaseParameters.Add(newParameter);
            }
        }

        foreach (var parameter in existing.Values) {
            entity.Parameters.Remove(parameter);
            dbContext.CaseParameters.Remove(parameter);
        }
    }

    private void SyncTracks(CaseEntity entity, CaseInstance instance)
    {
        var existing = entity.Tracks.ToDictionary(item => item.Id);
        foreach (var track in instance.Tracks) {
            if (existing.Remove(track.Id, out var trackEntity)) {
                trackEntity.Type = (int)track.Type;
                trackEntity.Message = track.Message;
                trackEntity.DataJson = JsonSerializer.Serialize(track.Data, JsonOptions);
                trackEntity.CreatedAtUtc = track.CreatedAtUtc;
            }
            else {
                var newTrack = new TrackEntity {
                    Id = track.Id,
                    CaseId = instance.Id,
                    Type = (int)track.Type,
                    Message = track.Message,
                    DataJson = JsonSerializer.Serialize(track.Data, JsonOptions),
                    CreatedAtUtc = track.CreatedAtUtc
                };
                entity.Tracks.Add(newTrack);
                dbContext.Tracks.Add(newTrack);
            }
        }

        foreach (var track in existing.Values) {
            entity.Tracks.Remove(track);
            dbContext.Tracks.Remove(track);
        }
    }

    private void SyncComments(DutyEntity entity, Duty duty)
    {
        var existing = entity.Comments.ToDictionary(item => item.Id);
        foreach (var comment in duty.Comments) {
            if (existing.Remove(comment.Id, out var commentEntity)) {
                commentEntity.AuthorUserId = comment.AuthorUserId;
                commentEntity.Text = comment.Text;
                commentEntity.CreatedAtUtc = comment.CreatedAtUtc;
            }
            else {
                var newComment = new DutyCommentEntity {
                    Id = comment.Id,
                    DutyId = duty.Id,
                    AuthorUserId = comment.AuthorUserId,
                    Text = comment.Text,
                    CreatedAtUtc = comment.CreatedAtUtc
                };
                entity.Comments.Add(newComment);
                dbContext.DutyComments.Add(newComment);
            }
        }

        foreach (var comment in existing.Values) {
            entity.Comments.Remove(comment);
            dbContext.DutyComments.Remove(comment);
        }
    }

    private CaseInstance CacheCase(CaseEntity entity)
    {
        if (_cases.TryGetValue(entity.Id, out var cached)) {
            return cached;
        }

        var instance = new CaseInstance {
            Id = entity.Id,
            WorkflowName = entity.WorkflowName,
            CurrentStep = entity.CurrentStep,
            Status = (CaseStatus)entity.Status,
            CreatedAtUtc = entity.CreatedAtUtc,
            CompletedAtUtc = entity.CompletedAtUtc
        };
        foreach (var parameter in entity.Parameters) {
            instance.FlowParameters[parameter.Name] = JsonSerializer.Deserialize<object?>(parameter.ValueJson, JsonOptions);
        }

        foreach (var track in entity.Tracks) {
            instance.Tracks.Add(new TrackEntry {
                Id = track.Id,
                Type = (TrackType)track.Type,
                Message = track.Message,
                Data = JsonSerializer.Deserialize<Dictionary<string, object?>>(track.DataJson, JsonOptions) ?? [],
                CreatedAtUtc = track.CreatedAtUtc
            });
        }

        _cases.Add(instance.Id, instance);
        _caseEntities.Add(entity.Id, entity);
        return instance;
    }

    private Duty CacheDuty(DutyEntity entity)
    {
        if (_duties.TryGetValue(entity.Id, out var cached)) {
            return cached;
        }

        var duty = new Duty {
            Id = entity.Id,
            CaseId = entity.CaseId,
            StepName = entity.StepName,
            Title = entity.Title,
            Assignee = entity.Assignee,
            Priority = entity.Priority,
            CreatedAtUtc = entity.CreatedAtUtc,
            CompletedAtUtc = entity.CompletedAtUtc
        };
        foreach (var comment in entity.Comments) {
            duty.Comments.Add(new DutyComment {
                Id = comment.Id,
                AuthorUserId = comment.AuthorUserId,
                Text = comment.Text,
                CreatedAtUtc = comment.CreatedAtUtc
            });
        }

        _duties.Add(duty.Id, duty);
        _dutyEntities.Add(entity.Id, entity);
        return duty;
    }

    private async Task<CaseEntity> GetOrCreateCaseEntityAsync(Guid caseId, CancellationToken cancellationToken)
    {
        if (_caseEntities.TryGetValue(caseId, out var entity)) {
            return entity;
        }

        entity = await dbContext.Cases
            .Include(item => item.Parameters)
            .Include(item => item.Tracks)
            .AsSplitQuery()
            .SingleOrDefaultAsync(item => item.Id == caseId, cancellationToken);
        if (entity is null) {
            entity = new CaseEntity { Id = caseId };
            dbContext.Cases.Add(entity);
        }

        _caseEntities[caseId] = entity;
        return entity;
    }

    private async Task<DutyEntity> GetOrCreateDutyEntityAsync(Guid dutyId, CancellationToken cancellationToken)
    {
        if (_dutyEntities.TryGetValue(dutyId, out var entity)) {
            return entity;
        }

        entity = await dbContext.Duties
            .Include(item => item.Comments)
            .SingleOrDefaultAsync(item => item.Id == dutyId, cancellationToken);
        if (entity is null) {
            entity = new DutyEntity { Id = dutyId };
            dbContext.Duties.Add(entity);
        }

        _dutyEntities[dutyId] = entity;
        return entity;
    }
}
