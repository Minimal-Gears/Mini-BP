using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MiniBP.BPMS.Tests;

public sealed class AuthenticationApiTests
{
    [Fact]
    public async Task Api_requires_authentication_and_denies_regular_user_supervisor_queries()
    {
        await using var factory = new SampleApiFactory();
        using var anonymousClient = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymousClient.GetAsync("/duties/all")).StatusCode);

        using var client = await factory.CreateAuthenticatedClientAsync("member@example.test", "MemberPass123!");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync("/duties/all")).StatusCode);

        using var me = await client.GetFromJsonAsync<JsonDocument>("/auth/me");
        Assert.False(me!.RootElement.GetProperty("isSupervisor").GetBoolean());
    }

    [Fact]
    public async Task Api_uses_authenticated_user_id_instead_of_spoofed_request_identity()
    {
        await using var factory = new SampleApiFactory();
        using var client = await factory.CreateAuthenticatedClientAsync("member@example.test", "MemberPass123!");
        using var response = await client.PostAsJsonAsync("/cases", new {
            WorkflowName = "LoanApplication",
            StartedByUserId = "spoofed-user-id",
            Parameters = new Dictionary<string, object?> { ["amount"] = 100m }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var caseJson = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var tracks = caseJson.RootElement.GetProperty("tracks");
        var startedBy = tracks[0].GetProperty("data").GetProperty("startedBy").GetString();
        using var me = await client.GetFromJsonAsync<JsonDocument>("/auth/me");

        Assert.Equal(me!.RootElement.GetProperty("id").GetString(), startedBy);
        Assert.NotEqual("spoofed-user-id", startedBy);
    }

    [Fact]
    public async Task Supervisor_bootstrap_grants_supervisor_query_access()
    {
        await using var factory = new SampleApiFactory();
        using var client = await factory.CreateAuthenticatedClientAsync(
            SampleApiFactory.SupervisorEmail,
            SampleApiFactory.SupervisorPassword);

        using var response = await client.GetAsync("/duties/all");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var me = await client.GetFromJsonAsync<JsonDocument>("/auth/me");
        Assert.True(me!.RootElement.GetProperty("isSupervisor").GetBoolean());
    }

    [Fact]
    public async Task Regular_user_cannot_claim_manager_duty_but_supervisor_can()
    {
        await using var factory = new SampleApiFactory();
        using var memberClient = await factory.CreateAuthenticatedClientAsync("member@example.test", "MemberPass123!");
        using var supervisorClient = await factory.CreateAuthenticatedClientAsync(
            SampleApiFactory.SupervisorEmail,
            SampleApiFactory.SupervisorPassword);

        using var startResponse = await memberClient.PostAsJsonAsync("/cases", new {
            WorkflowName = "LoanApplication",
            Parameters = new Dictionary<string, object?> { ["amount"] = 6000m }
        });
        Assert.Equal(HttpStatusCode.Created, startResponse.StatusCode);
        using var caseJson = JsonDocument.Parse(await startResponse.Content.ReadAsStringAsync());
        using var inbox = await memberClient.GetFromJsonAsync<JsonDocument>("/duties");
        Assert.Empty(inbox!.RootElement.EnumerateArray());
        using var unassigned = await memberClient.GetFromJsonAsync<JsonDocument>("/duties/unassigned");
        var submitDutyId = unassigned!.RootElement[0].GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK,
            (await memberClient.PostAsync($"/duties/{submitDutyId}/claim", null)).StatusCode);
        using var completeResponse = await memberClient.PostAsJsonAsync(
            $"/duties/{submitDutyId}/complete",
            new {
                Parameters = new Dictionary<string, object?> { ["amount"] = 6000m },
                TransitionName = (string?)null,
                Comment = (string?)null
            });
        Assert.Equal(HttpStatusCode.OK, completeResponse.StatusCode);

        using var memberParticipatedDuties = await memberClient.GetFromJsonAsync<JsonDocument>("/duties/participated");
        Assert.DoesNotContain(
            memberParticipatedDuties!.RootElement.EnumerateArray(),
            duty => duty.GetProperty("stepName").GetString() == "ManagerApproval");

        using var supervisorDuties = await supervisorClient.GetFromJsonAsync<JsonDocument>("/duties/all");
        var managerDuty = supervisorDuties!.RootElement.EnumerateArray()
            .Single(duty => duty.GetProperty("stepName").GetString() == "ManagerApproval");
        var managerDutyId = managerDuty.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await memberClient.GetAsync($"/duties/{managerDutyId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await memberClient.PostAsync($"/duties/{managerDutyId}/claim", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await supervisorClient.PostAsync($"/duties/{managerDutyId}/claim", null)).StatusCode);
        Assert.NotEqual(Guid.Empty, caseJson.RootElement.GetProperty("id").GetGuid());
    }

    private sealed class SampleApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"minibp-auth-tests-{Guid.NewGuid():N}.db");
        private readonly Dictionary<string, string?> _originalEnvironment = [];

        public const string SupervisorEmail = "supervisor@example.test";
        public const string SupervisorPassword = "SupervisorPass123!";

        public SampleApiFactory()
        {
            SetEnvironmentVariable("Database__Provider", "SQLite");
            SetEnvironmentVariable("ConnectionStrings__MiniBP_SQLite", $"Data Source={_databasePath}");
            SetEnvironmentVariable("BootstrapSupervisor__Email", SupervisorEmail);
            SetEnvironmentVariable("BootstrapSupervisor__Password", SupervisorPassword);
        }

        private void SetEnvironmentVariable(string name, string value)
        {
            _originalEnvironment[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        public async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password)
        {
            var client = CreateClient();
            using var registration = await client.PostAsJsonAsync("/auth/register", new {
                Email = email,
                Password = password
            });
            if (email != SupervisorEmail && registration.StatusCode != HttpStatusCode.OK)
            {
                Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
            }

            using var login = await client.PostAsJsonAsync("/auth/login", new {
                Email = email,
                Password = password
            });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);

            using var tokenResponse = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            var accessToken = tokenResponse.RootElement.GetProperty("accessToken").GetString();
            Assert.False(string.IsNullOrWhiteSpace(accessToken));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return client;
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            foreach (var (name, value) in _originalEnvironment)
            {
                Environment.SetEnvironmentVariable(name, value);
            }

            if (File.Exists(_databasePath))
            {
                File.Delete(_databasePath);
            }
        }
    }
}
