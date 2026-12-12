using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MiniBP.BPMS.Abstractions;
using MiniBP.Persistence.EntityFrameworkCore;
using MiniBP.Samples.Api.Contracts;
using MiniBP.Samples.Api.Identity;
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

builder.Services.AddDbContext<SampleIdentityDbContext>(ConfigureIdentityDbContext);
builder.Services.AddMiniBpEntityFrameworkPersistence(ConfigureDbContext);
builder.Services.AddIdentityApiEndpoints<IdentityUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<SampleIdentityDbContext>();
builder.Services.AddScoped<IUserClaimsPrincipalFactory<IdentityUser>, SampleUserClaimsPrincipalFactory>();
builder.Services.Configure<IdentityOptions>(options => {
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("CartableUser", policy => policy.RequireRole("User", SupervisorBootstrapper.RoleName))
    .AddPolicy("Supervisor", policy => policy.RequireRole(SupervisorBootstrapper.RoleName));

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope()) {
    await scope.ServiceProvider.GetRequiredService<MiniBpDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<SampleIdentityDbContext>().Database.MigrateAsync();
}

await SupervisorBootstrapper.ProvisionAsync(app.Services, app.Configuration);

app.UseCors("CartableWeb");
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment()) {
    app.MapOpenApi();
    app.MapScalarApiReference(options => options
        .WithTitle("Mini-BP Sample API")
        .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient));
}

var workflows = app.Services.GetRequiredService<IWorkflowRegistry>();
workflows.Register(LoanApplicationWorkflow.Build());
workflows.Register(AdvertisementWorkflow.Build());

app.MapGroup("/auth").MapIdentityApi<IdentityUser>();
app.MapGet("/auth/me", (ClaimsPrincipal actor) => TypedResults.Ok(new {
    Id = SampleAuthorization.GetUserId(actor),
    Email = actor.FindFirstValue(ClaimTypes.Email),
    IsSupervisor = SampleAuthorization.IsSupervisor(actor)
})).RequireAuthorization("CartableUser");

app.MapGet("/", () => TypedResults.Ok(new {
    name = "Mini-BP Sample API",
    workflows = workflows.GetAll().Select(workflow => workflow.Name)
}));

app.MapGet("/workflows", (IWorkflowRegistry registry) =>
    TypedResults.Ok(registry.GetAll().Select(workflow => new {
        workflow.Name,
        Steps = workflow.Steps.Values.Select(step => new { step.Name, Type = step.Type.ToString(), step.Title, step.FormRoute })
    })));

app.MapPost("/cases", async Task<IResult> (
    StartWorkflowCaseRequest request,
    ClaimsPrincipal actor,
    ICaseService caseService,
    CancellationToken cancellationToken) =>
{
    var userId = SampleAuthorization.GetUserId(actor);
    if (userId is null) {
        return Results.Unauthorized();
    }

    var instance = await caseService.StartCaseAsync(new StartCaseRequest {
        WorkflowName = request.WorkflowName,
        StartedByUserId = userId,
        Parameters = request.Parameters
    }, cancellationToken);

    return TypedResults.Created($"/cases/{instance.Id}", instance);
}).RequireAuthorization("CartableUser");

app.MapGet("/cases", async Task<IResult> (
    ClaimsPrincipal actor,
    ICaseService caseService,
    CancellationToken cancellationToken) =>
{
    var instances = await caseService.GetCasesAsync(cancellationToken);
    if (SampleAuthorization.IsSupervisor(actor)) {
        return Results.Ok(instances);
    }

    var userId = SampleAuthorization.GetUserId(actor)!;
    return Results.Ok(instances.Where(instance => SampleAuthorization.HasParticipated(instance, userId)));
}).RequireAuthorization("CartableUser");

app.MapGet("/cases/{caseId:guid}", async Task<IResult> (
    Guid caseId,
    ClaimsPrincipal actor,
    ICaseService caseService,
    CancellationToken cancellationToken) =>
{
    var instance = await caseService.GetCaseAsync(caseId, cancellationToken);
    if (instance is null) {
        return Results.NotFound();
    }

    var userId = SampleAuthorization.GetUserId(actor)!;
    return SampleAuthorization.IsSupervisor(actor) || SampleAuthorization.HasParticipated(instance, userId)
        ? Results.Ok(instance)
        : Results.Forbid();
}).RequireAuthorization("CartableUser");

app.MapGet("/duties", async (
    ClaimsPrincipal actor,
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
{
    var userId = SampleAuthorization.GetUserId(actor)!;
    return TypedResults.Ok(await dutyService.GetInboxAsync(userId, cancellationToken));
}).RequireAuthorization("CartableUser");

app.MapGet("/duties/unassigned", async (
    ClaimsPrincipal actor,
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
{
    var isSupervisor = SampleAuthorization.IsSupervisor(actor);
    var duties = await dutyService.GetAllDutiesAsync(cancellationToken);
    return TypedResults.Ok(duties.Where(duty =>
        !duty.IsCompleted
        && duty.Assignee is null
        && (isSupervisor || !string.Equals(duty.StepName, "ManagerApproval", StringComparison.OrdinalIgnoreCase))));
}).RequireAuthorization("CartableUser");

app.MapGet("/duties/participated", async (
    ClaimsPrincipal actor,
    ICaseService caseService,
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
{
    var userId = SampleAuthorization.GetUserId(actor)!;
    var caseIds = (await caseService.GetCasesAsync(cancellationToken))
        .Where(instance => SampleAuthorization.HasParticipated(instance, userId))
        .Select(instance => instance.Id)
        .ToHashSet();
    var duties = await dutyService.GetAllDutiesAsync(cancellationToken);
    var isSupervisor = SampleAuthorization.IsSupervisor(actor);
    return TypedResults.Ok(duties.Where(duty =>
        caseIds.Contains(duty.CaseId)
        && SampleAuthorization.CanReadDuty(duty, userId, isSupervisor)));
}).RequireAuthorization("CartableUser");

app.MapGet("/duties/all", async (
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
    TypedResults.Ok(await dutyService.GetAllDutiesAsync(cancellationToken)))
    .RequireAuthorization("Supervisor");

app.MapGet("/duties/{dutyId:guid}", async Task<IResult> (
    Guid dutyId,
    ClaimsPrincipal actor,
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
{
    var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
    if (duty is null) {
        return Results.NotFound();
    }

    var userId = SampleAuthorization.GetUserId(actor)!;
    return SampleAuthorization.CanReadDuty(duty, userId, SampleAuthorization.IsSupervisor(actor))
        ? Results.Ok(duty)
        : Results.Forbid();
}).RequireAuthorization("CartableUser");

app.MapPost("/duties/{dutyId:guid}/claim", async Task<IResult> (
    Guid dutyId,
    ClaimsPrincipal actor,
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
{
    var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
    if (duty is null) {
        return Results.NotFound();
    }

    var userId = SampleAuthorization.GetUserId(actor)!;
    var isSupervisor = SampleAuthorization.IsSupervisor(actor);
    if (duty.IsCompleted
        || (duty.Assignee is not null && !string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase))
        || (string.Equals(duty.StepName, "ManagerApproval", StringComparison.OrdinalIgnoreCase) && !isSupervisor)) {
        return Results.Forbid();
    }

    return Results.Ok(await dutyService.ClaimDutyAsync(dutyId, userId, cancellationToken));
}).RequireAuthorization("CartableUser");

app.MapPost("/duties/{dutyId:guid}/complete", async Task<IResult> (
    Guid dutyId,
    CompleteDutyApiRequest request,
    ClaimsPrincipal actor,
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
{
    var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
    if (duty is null) {
        return Results.NotFound();
    }

    var userId = SampleAuthorization.GetUserId(actor)!;
    if (!string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase)) {
        return Results.Forbid();
    }

    return Results.Ok(await dutyService.CompleteDutyAsync(dutyId, new CompleteDutyRequest {
        CompletedByUserId = userId,
        TransitionName = request.TransitionName,
        Comment = request.Comment,
        Parameters = request.Parameters
    }, cancellationToken));
}).RequireAuthorization("CartableUser");

app.MapPost("/duties/{dutyId:guid}/comments", async Task<IResult> (
    Guid dutyId,
    AddCommentRequest request,
    ClaimsPrincipal actor,
    IDutyService dutyService,
    CancellationToken cancellationToken) =>
{
    var duty = await dutyService.GetDutyAsync(dutyId, cancellationToken);
    if (duty is null) {
        return Results.NotFound();
    }

    var userId = SampleAuthorization.GetUserId(actor)!;
    if (!SampleAuthorization.IsSupervisor(actor)
        && !string.Equals(duty.Assignee, userId, StringComparison.OrdinalIgnoreCase)) {
        return Results.Forbid();
    }

    return Results.Ok(await dutyService.AddCommentAsync(dutyId, userId, request.Text, cancellationToken));
}).RequireAuthorization("CartableUser");

app.Run();

void ConfigureDbContext(DbContextOptionsBuilder options)
{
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
}

void ConfigureIdentityDbContext(DbContextOptionsBuilder options)
{
    switch (databaseProvider) {
        case "PostgreSQL":
            options.UseNpgsql(connectionString, provider => provider.MigrationsHistoryTable("__SampleIdentityMigrationsHistory"));
            break;
        case "SqlServer":
            options.UseSqlServer(connectionString, provider => provider.MigrationsHistoryTable("__SampleIdentityMigrationsHistory"));
            break;
        case "SQLite":
            options.UseSqlite(connectionString, provider => provider.MigrationsHistoryTable("__SampleIdentityMigrationsHistory"));
            break;
    }
}

public partial class Program
{
}
