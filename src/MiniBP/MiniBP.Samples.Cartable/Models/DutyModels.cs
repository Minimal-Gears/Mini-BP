namespace MiniBP.Samples.Cartable.Models;

public sealed class DutyModel
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public string StepName { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Assignee { get; set; }
    public int Priority { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public List<DutyCommentModel> Comments { get; set; } = [];
}

public sealed class DutyCommentModel
{
    public Guid Id { get; set; }
    public string AuthorUserId { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class CaseModel
{
    public Guid Id { get; set; }
    public string WorkflowName { get; set; } = "";
    public string CurrentStep { get; set; } = "";
    public CaseStatus Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Dictionary<string, object?> FlowParameters { get; set; } = [];
    public List<TrackModel> Tracks { get; set; } = [];
}

public sealed class TrackModel
{
    public Dictionary<string, object?> Data { get; set; } = [];
}

public enum CaseStatus
{
    Draft,
    ToDo,
    Done,
    Cancelled,
    Paused
}
