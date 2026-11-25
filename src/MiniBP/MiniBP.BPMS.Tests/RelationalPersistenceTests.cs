using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniBP.BPMS.Abstractions;
using MiniBP.Persistence.EntityFrameworkCore;

namespace MiniBP.BPMS.Tests;

public sealed class RelationalPersistenceTests
{
    [Fact]
    public async Task Case_Duty_Parameters_Tracks_And_Comments_Survive_Separate_Scopes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var workflow = WorkflowBuilder
            .Create("PersistedFlow")
            .StartWith("Start")
            .Then("CheckCase")
            .ServiceStep("CheckCase", step => step.Run(async (context, cancellationToken) => {
                var caseService = context.Services.GetRequiredService<ICaseService>();
                if (await caseService.GetCaseAsync(context.Case.Id, cancellationToken) is null) {
                    throw new InvalidOperationException("The active case was not available during workflow execution.");
                }
            }))
            .Then("Review")
            .UserStep("Review", step => step.Title("Review request"))
            .Then("Done")
            .EndWith("Done")
            .Build();
        var registry = new InMemoryWorkflowRegistry();
        registry.Register(workflow);

        var services = new ServiceCollection();
        services.AddSingleton<IWorkflowRegistry>(registry);
        services.AddMiniBpEntityFrameworkPersistence(options => options.UseSqlite(connection));
        await using var provider = services.BuildServiceProvider();

        await using (var scope = provider.CreateAsyncScope()) {
            await scope.ServiceProvider.GetRequiredService<MiniBpDbContext>().Database.EnsureCreatedAsync();
        }

        Guid caseId;
        Guid dutyId;
        await using (var scope = provider.CreateAsyncScope()) {
            var instance = await scope.ServiceProvider.GetRequiredService<ICaseService>().StartCaseAsync(new StartCaseRequest {
                WorkflowName = workflow.Name,
                Parameters = new Dictionary<string, object?> { ["amount"] = 1200 }
            });
            caseId = instance.Id;
            dutyId = Assert.Single(await scope.ServiceProvider.GetRequiredService<IDutyService>().GetInboxAsync()).Id;
        }

        await using (var scope = provider.CreateAsyncScope()) {
            var caseService = scope.ServiceProvider.GetRequiredService<ICaseService>();
            var dutyService = scope.ServiceProvider.GetRequiredService<IDutyService>();
            var persistedCase = await caseService.GetCaseAsync(caseId);
            Assert.NotNull(persistedCase);
            Assert.Equal(CaseStatus.ToDo, persistedCase.Status);
            Assert.Equal(1200, Assert.IsType<JsonElement>(persistedCase.FlowParameters["amount"]).GetInt32());
            Assert.Contains(persistedCase.Tracks, track => track.Type == TrackType.DutyCreated);

            await dutyService.AddCommentAsync(dutyId, "reviewer", "Reviewed.");
            await dutyService.CompleteDutyAsync(dutyId, new CompleteDutyRequest {
                CompletedByUserId = "reviewer"
            });
        }

        await using (var scope = provider.CreateAsyncScope()) {
            var persistedCase = await scope.ServiceProvider.GetRequiredService<ICaseService>().GetCaseAsync(caseId);
            var persistedDuty = await scope.ServiceProvider.GetRequiredService<IDutyService>().GetDutyAsync(dutyId);

            Assert.NotNull(persistedCase);
            Assert.Equal(CaseStatus.Done, persistedCase.Status);
            Assert.Contains(persistedCase.Tracks, track => track.Type == TrackType.DutyCompleted);
            Assert.NotNull(persistedDuty);
            Assert.True(persistedDuty.IsCompleted);
            Assert.Equal("Reviewed.", Assert.Single(persistedDuty.Comments).Text);
        }
    }
}
