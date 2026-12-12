using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MiniBP.BPMS.Abstractions;
using MiniBP.Persistence.EntityFrameworkCore;
using MiniBP.Samples.Api.Contracts;
using MiniBP.Samples.Api.Workflows;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddPolicy("CartableWeb", policy =>
    policy.WithOrigins("http://localhost:5220", "https://localhost:7026")
        .AllowAnyHeader()
        .AllowAnyMethod()));
builder.Services.AddSingleton<IWorkflowRegistry, InMemoryWorkflowRegistry>();
var databaseProvider = builder.Configuration["Database:Provider"] ?? "PostgreSQL";
var connectionStringName = databaseProvider switch {
    "PostgreSQL" => "MiniBP_PostgreSQL",
    "SqlServer" => "MiniBP_SqlServer",
    "SQLite" => "MiniBP_SQLite",
    _ => throw new InvalidOperationException($"Unsupported database provider '{databaseProvider}'.")
};
var connectionString = builder.Configuration.GetConnectionString(connectionStringName)
    ?? throw new InvalidOperationException($"Connection string '{connectionStringName}' is not configured.");

builder.Services.AddMiniBpEntityFrameworkPersistence(options => {
    switch (databaseProvider) {
        case "PostgreSQL":
            options.UseNpgsql(connectionString);
            break;
        case "SqlServer":
            options.UseSqlServer(connectionString);
            break;
        case "SQLite":
            options.UseSqlite(connectionString);
            break;
    }
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope()) {
    await scope.ServiceProvider.GetRequiredService<MiniBpDbContext>().Database.MigrateAsync();
}

app.UseCors("CartableWeb");

if (app.Environment.IsDevelopment()) {
    app.MapOpenApi();
    app.MapScalarApiReference(options => options
        .WithTitle("Mini-BP Sample API")
        .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient));
}

var workflows = app.Services.GetRequiredService<IWorkflowRegistry>();
workflows.Register(LoanApplicationWorkflow.Build());
workflows.Register(AdvertisementWorkflow.Build());

app.MapGet("/", () => TypedResults.Ok(new {
    name = "Mini-BP Sample API",
    workflows = workflows.GetAll().Select(workflow => workflow.Name)
}));

app.MapGet("/workflows", (IWorkflowRegistry registry) =>
    TypedResults.Ok(registry.GetAll().Select(workflow => new {
        workflow.Name,
        Steps = workflow.Steps.Values.Select(step => new { step.Name, Type = step.Type.ToString(), step.Title, step.FormRoute })
    })));

app.MapPost("/cases", async (StartWorkflowCaseRequest request, ICaseService caseService, CancellationToken cancellationToken) =>
{
    var instance = await caseService.StartCaseAsync(new StartCaseRequest {
        WorkflowName = request.WorkflowName,
        StartedByUserId = request.StartedByUserId ?? "sample-user",
        Parameters = request.Parameters
    }, cancellationToken);

    return TypedResults.Created($"/cases/{instance.Id}", instance);
});

app.MapGet("/cases", async (ICaseService caseService, CancellationToken cancellationToken) =>
    TypedResults.Ok(await caseService.GetCasesAsync(cancellationToken)));

app.MapGet("/cases/{caseId:guid}", async Task<IResult> (Guid caseId, ICaseService caseService, CancellationToken cancellationToken) =>
{
    var instance = await caseService.GetCaseAsync(caseId, cancellationToken);
    return instance is null ? Results.NotFound() : Results.Ok(instance);
});

app.MapGet("/duties", async (string userId, IDutyService dutyService, CancellationToken cancellationToken) =>
    TypedResults.Ok(await dutyService.GetInboxAsync(userId, cancellationToken)));

app.MapGet("/duties/all", async (IDutyService dutyService, CancellationToken cancellationToken) =>
    TypedResults.Ok(await dutyService.GetAllDutiesAsync(cancellationToken)));

app.MapGet("/duties/{dutyId:guid}", async Task<IResult> (Guid dutyId, IDutyService dutyService, CancellationToken cancellationToken) =>
{
    var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
    return duty is null ? Results.NotFound() : Results.Ok(duty);
});

app.MapPost("/duties/{dutyId:guid}/claim", async (Guid dutyId, ClaimDutyRequest request, IDutyService dutyService, CancellationToken cancellationToken) =>
    TypedResults.Ok(await dutyService.ClaimDutyAsync(dutyId, request.UserId, cancellationToken)));

app.MapPost("/duties/{dutyId:guid}/complete", async (Guid dutyId, CompleteDutyApiRequest request, IDutyService dutyService, CancellationToken cancellationToken) =>
    TypedResults.Ok(await dutyService.CompleteDutyAsync(dutyId, new CompleteDutyRequest {
        CompletedByUserId = request.UserId,
        TransitionName = request.TransitionName,
        Comment = request.Comment,
        Parameters = request.Parameters
    }, cancellationToken)));

app.MapPost("/duties/{dutyId:guid}/comments", async (Guid dutyId, AddCommentRequest request, IDutyService dutyService, CancellationToken cancellationToken) =>
    TypedResults.Ok(await dutyService.AddCommentAsync(dutyId, request.UserId, request.Text, cancellationToken)));

app.Run();
