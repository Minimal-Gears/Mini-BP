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
using MiniBP.Samples.Api.Endpoints;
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
    await scope.ServiceProvider.GetRequiredService<MiniBpDbContext>().Database.InitializeMiniBpDatabaseAsync();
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

app.MapAuthEndpoints();
app.MapSystemEndpoints();
app.MapCaseEndpoints();
app.MapDutyEndpoints();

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
