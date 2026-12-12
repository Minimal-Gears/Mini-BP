using System.Net.Http.Json;
using MiniBP.Samples.Cartable.Models;

namespace MiniBP.Samples.Cartable.Services;

public sealed class DutyApiClient(HttpClient http)
{
    public async Task<CaseModel> StartCaseAsync(string startedByUserId, decimal amount)
        => await StartWorkflowCaseAsync("LoanApplication", startedByUserId, new Dictionary<string, object?> {
            ["amount"] = amount
        });

    public async Task<CaseModel> StartWorkflowCaseAsync(
        string workflowName,
        string startedByUserId,
        Dictionary<string, object?> parameters)
    {
        var response = await http.PostAsJsonAsync("cases", new
        {
            WorkflowName = workflowName,
            StartedByUserId = startedByUserId,
            Parameters = parameters
        });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<CaseModel>()
            ?? throw new InvalidOperationException("The API returned an empty case.");
    }

    public async Task<IReadOnlyCollection<DutyModel>> GetInboxAsync(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return await http.GetFromJsonAsync<IReadOnlyCollection<DutyModel>>($"duties?userId={Uri.EscapeDataString(userId)}")
            ?? [];
    }

    public async Task<IReadOnlyCollection<DutyModel>> GetAllDutiesAsync() =>
        await http.GetFromJsonAsync<IReadOnlyCollection<DutyModel>>("duties/all")
        ?? [];

    public async Task<IReadOnlyCollection<CaseModel>> GetCasesAsync() =>
        await http.GetFromJsonAsync<IReadOnlyCollection<CaseModel>>("cases")
        ?? [];

    public async Task<IReadOnlyCollection<WorkflowModel>> GetWorkflowsAsync() =>
        await http.GetFromJsonAsync<IReadOnlyCollection<WorkflowModel>>("workflows")
        ?? [];

    public Task<DutyModel?> GetDutyAsync(Guid dutyId) =>
        http.GetFromJsonAsync<DutyModel>($"duties/{dutyId}");

    public async Task<DutyModel> ClaimDutyAsync(Guid dutyId, string userId)
    {
        var response = await http.PostAsJsonAsync($"duties/{dutyId}/claim", new { UserId = userId });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<DutyModel>()
            ?? throw new InvalidOperationException("The API returned an empty duty.");
    }

    public async Task<DutyModel> CompleteDutyAsync(
        Guid dutyId,
        string userId,
        string? transitionName,
        string? comment,
        Dictionary<string, object?> parameters)
    {
        var response = await http.PostAsJsonAsync($"duties/{dutyId}/complete", new
        {
            UserId = userId,
            TransitionName = transitionName,
            Comment = comment,
            Parameters = parameters
        });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<DutyModel>()
            ?? throw new InvalidOperationException("The API returned an empty duty.");
    }

    public async Task AddCommentAsync(Guid dutyId, string userId, string text)
    {
        var response = await http.PostAsJsonAsync($"duties/{dutyId}/comments", new
        {
            UserId = userId,
            Text = text
        });
        await EnsureSuccessAsync(response);
    }

    public Task<CaseModel?> GetCaseAsync(Guid caseId) =>
        http.GetFromJsonAsync<CaseModel>($"cases/{caseId}");

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var details = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(details)
                    ? $"The API returned HTTP {(int)response.StatusCode}."
                    : details);
        }
    }
}
