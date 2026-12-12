namespace MiniBP.Samples.Api.Contracts;

public sealed record StartWorkflowCaseRequest(
    Dictionary<string, object?> Parameters,
    string WorkflowName = "LoanApplication");

public sealed record CompleteDutyApiRequest(string? TransitionName, string? Comment, Dictionary<string, object?> Parameters);

public sealed record AddCommentRequest(string Text);
