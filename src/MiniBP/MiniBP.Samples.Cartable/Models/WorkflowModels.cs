namespace MiniBP.Samples.Cartable.Models;

public sealed class WorkflowModel
{
    public string Name { get; set; } = "";
    public List<WorkflowStepModel> Steps { get; set; } = [];
}

public sealed class WorkflowStepModel
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string? Title { get; set; }
    public string? FormRoute { get; set; }

    public string? GetFormRoute(Guid dutyId) =>
        FormRoute?.Replace("{dutyId}", dutyId.ToString(), StringComparison.OrdinalIgnoreCase);
}
