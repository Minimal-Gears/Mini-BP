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
        await AssertRelationalPersistenceAsync(options => options.UseSqlite(connection), supportsSchema: false);
    }

    [SqlServerIntegrationFact]
    public async Task SqlServer_Migrations_And_Persistence_Work()
    {
        var connectionString = GetRequiredConnectionString("ConnectionStrings__MiniBP_SqlServer");
        await AssertRelationalPersistenceAsync(options => options.UseSqlServer(connectionString), supportsSchema: true);
    }

    [PostgreSqlIntegrationFact]
    public async Task PostgreSql_Migrations_And_Persistence_Work()
    {
        var connectionString = GetRequiredConnectionString("ConnectionStrings__MiniBP_PostgreSQL");
        await AssertRelationalPersistenceAsync(options => options.UseNpgsql(connectionString), supportsSchema: true);
    }

    private static async Task AssertRelationalPersistenceAsync(Action<DbContextOptionsBuilder> configureDbContext, bool supportsSchema)
    {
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
        services.AddMiniBpEntityFrameworkPersistence(configureDbContext);
        await using var provider = services.BuildServiceProvider();

        await using (var scope = provider.CreateAsyncScope()) {
            var database = scope.ServiceProvider.GetRequiredService<MiniBpDbContext>().Database;
            await database.InitializeMiniBpDatabaseAsync();
            if (supportsSchema) {
                Assert.Contains("20261230161937_InitialCreate", await database.GetAppliedMigrationsAsync());
                Assert.Empty(await database.GetPendingMigrationsAsync());
                var tableSchemas = await database.SqlQueryRaw<string>(
                        "SELECT table_schema AS Value FROM information_schema.tables " +
                        "WHERE table_name IN ('Cases', 'CaseParameters', 'CaseTracks', 'Duties', 'DutyComments')")
                    .ToListAsync();
                Assert.Equal(5, tableSchemas.Count);
                Assert.All(tableSchemas, schema => Assert.Equal(MiniBpPersistenceOptions.DefaultSchema, schema));
            }
        }

        Guid caseId;
        Guid dutyId;
        await using (var scope = provider.CreateAsyncScope()) {
            var instance = await scope.ServiceProvider.GetRequiredService<ICaseService>().StartCaseAsync(new StartCaseRequest {
                WorkflowName = workflow.Name,
                Parameters = new Dictionary<string, object?> { ["amount"] = 1200 }
            });
            caseId = instance.Id;
            dutyId = Assert.Single(
                await scope.ServiceProvider.GetRequiredService<IDutyService>().GetAllDutiesAsync(),
                duty => duty.CaseId == caseId).Id;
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

    private static string GetRequiredConnectionString(string environmentVariable)
    {
        return Environment.GetEnvironmentVariable(environmentVariable)
            ?? throw new InvalidOperationException($"Environment variable '{environmentVariable}' must be set.");
    }
}

public sealed class SqlServerIntegrationFactAttribute : FactAttribute
{
    public SqlServerIntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__MiniBP_SqlServer"))) {
            Skip = "Set ConnectionStrings__MiniBP_SqlServer to run SQL Server integration tests.";
        }
    }
}

public sealed class PostgreSqlIntegrationFactAttribute : FactAttribute
{
    public PostgreSqlIntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__MiniBP_PostgreSQL"))) {
            Skip = "Set ConnectionStrings__MiniBP_PostgreSQL to run PostgreSQL integration tests.";
        }
    }
}
