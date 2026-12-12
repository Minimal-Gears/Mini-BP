using System.Net;
using System.Net.Http.Json;
using MiniBP.Samples.Cartable.Models;

namespace MiniBP.Samples.Cartable.Services;

public sealed class DutyApiClient(CartableApiTransport api)
{
    public async Task<CaseModel> StartCaseAsync(decimal amount) =>
        await StartWorkflowCaseAsync("LoanApplication", new Dictionary<string, object?> {
            ["amount"] = amount
        });

    public async Task<CaseModel> StartWorkflowCaseAsync(
        string workflowName,
        Dictionary<string, object?> parameters)
    {
        using var response = await api.PostAsJsonAsync("cases", new {
            WorkflowName = workflowName,
            Parameters = parameters
        });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<CaseModel>()
            ?? throw new InvalidOperationException("The API returned an empty case.");
    }

    public async Task<IReadOnlyCollection<DutyModel>> GetInboxAsync() =>
        await GetRequiredAsync<IReadOnlyCollection<DutyModel>>("duties") ?? [];

    public async Task<IReadOnlyCollection<DutyModel>> GetUnassignedAsync() =>
        await GetRequiredAsync<IReadOnlyCollection<DutyModel>>("duties/unassigned") ?? [];

    public async Task<IReadOnlyCollection<DutyModel>> GetParticipatedDutiesAsync() =>
        await GetRequiredAsync<IReadOnlyCollection<DutyModel>>("duties/participated") ?? [];

    public async Task<IReadOnlyCollection<DutyModel>> GetAllDutiesAsync() =>
        await GetRequiredAsync<IReadOnlyCollection<DutyModel>>("duties/all") ?? [];

    public async Task<IReadOnlyCollection<CaseModel>> GetCasesAsync() =>
        await GetRequiredAsync<IReadOnlyCollection<CaseModel>>("cases") ?? [];

    public async Task<IReadOnlyCollection<WorkflowModel>> GetWorkflowsAsync() =>
        await GetRequiredAsync<IReadOnlyCollection<WorkflowModel>>("workflows") ?? [];

    public Task<DutyModel?> GetDutyAsync(Guid dutyId) =>
        GetOptionalAsync<DutyModel>($"duties/{dutyId}");

    public async Task<DutyModel> ClaimDutyAsync(Guid dutyId)
    {
        using var response = await api.PostAsync($"duties/{dutyId}/claim");
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<DutyModel>()
            ?? throw new InvalidOperationException("The API returned an empty duty.");
    }

    public async Task<DutyModel> CompleteDutyAsync(
        Guid dutyId,
        string? transitionName,
        string? comment,
        Dictionary<string, object?> parameters)
    {
        using var response = await api.PostAsJsonAsync($"duties/{dutyId}/complete", new {
            TransitionName = transitionName,
            Comment = comment,
            Parameters = parameters
        });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<DutyModel>()
            ?? throw new InvalidOperationException("The API returned an empty duty.");
    }

    public async Task AddCommentAsync(Guid dutyId, string text)
    {
        using var response = await api.PostAsJsonAsync($"duties/{dutyId}/comments", new { Text = text });
        await EnsureSuccessAsync(response);
    }

    public Task<CaseModel?> GetCaseAsync(Guid caseId) =>
        GetOptionalAsync<CaseModel>($"cases/{caseId}");

    private async Task<T?> GetRequiredAsync<T>(string uri)
    {
        using var response = await api.GetAsync(uri);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>();
    }

    private async Task<T?> GetOptionalAsync<T>(string uri)
    {
        using var response = await api.GetAsync(uri);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }

        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>();
    }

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
