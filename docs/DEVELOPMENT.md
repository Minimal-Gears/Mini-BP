# Mini-BP Developer Guide

## Requirements

- .NET 10 SDK
- An IDE or editor with C# support

## Build and Test

Run commands from `src/MiniBP`.

```bash
dotnet build MiniBP.sln
dotnet test MiniBP.sln
```

The current test suite contains 14 xUnit tests.

## Run the Sample API

```bash
cd src/MiniBP/MiniBP.Samples.Api
dotnet run
```

In Development mode, OpenAPI and Scalar are available through the host configuration.
The sample uses PostgreSQL and applies the EF Core migrations shipped with `MiniBP.Persistence.EntityFrameworkCore` on startup.

Configuration follows the standard ASP.NET Core conventions: the content root is the working directory, and the project uses `Microsoft.NET.Sdk.Web`, which copies `appsettings*.json` to the output folder on build. Run the host from the project directory (or set the working directory of your IDE run configuration to it); launching it from another directory produces `Connection string 'MiniBP' is not configured.`

The connection string is read from `ConnectionStrings:MiniBP`. The tracked `appsettings.json` only contains a placeholder password, so store the real value in user secrets or pass it as an environment variable:

```bash
cd src/MiniBP/MiniBP.Samples.Api
dotnet user-secrets set "ConnectionStrings:MiniBP" "Host=localhost;Port=5432;Database=MiniBP;Username=postgres;Password=<your-password>"
# or
export ConnectionStrings__MiniBP="Host=localhost;Port=5432;Database=MiniBP;Username=postgres;Password=<your-password>"
```

User secrets are loaded automatically in the `Development` environment, which is what `dotnet run` uses through `launchSettings.json`. Use the environment variable for other environments.

The database itself must exist; `Database.MigrateAsync()` creates the tables but not the database. For a local instance:

```bash
docker run -d --name postgres -e POSTGRES_PASSWORD=<your-password> -p 5432:5432 postgres
docker exec postgres createdb -U postgres MiniBP
```

## Configure relational persistence

Reference `MiniBP.Persistence.EntityFrameworkCore` and register the EF Core runtime store with the provider and connection string of your choice:

```csharp
builder.Services.AddMiniBpEntityFrameworkPersistence(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("MiniBP")));
```

Use `UseSqlServer(...)` or `UseSqlite(...)` in the same registration callback for those providers. Runtime case data is durable; code-first workflow definitions must still be registered by the host at startup.

## Database Migrations

The persistence library ships EF Core migrations and a design-time factory. Add a migration after changing the model:

```bash
cd src/MiniBP
dotnet ef migrations add <MigrationName> \
  --project MiniBP.Persistence.EntityFrameworkCore \
  --startup-project MiniBP.Persistence.EntityFrameworkCore \
  --output-dir Migrations
```

The sample host applies pending migrations at startup with `Database.MigrateAsync()`. Existing databases created before migrations were introduced must be recreated or baselined by inserting the initial migration into `__EFMigrationsHistory`.

The design-time factory uses SQLite so migrations can be generated without a running database. The shipped migrations omit provider-specific store types (`.HasColumnType("TEXT")`, `.HasColumnType("INTEGER")`) so the same schema is created for SQLite, SQL Server, and PostgreSQL. When you add a migration, remove the `.HasColumnType(...)` lines from the new migration, its `.Designer.cs`, and `MiniBpDbContextModelSnapshot.cs`; otherwise the store types leak into the snapshot and the host provider reports `PendingModelChangesWarning` at startup.

## Main API Areas

| Area | Operations |
|---|---|
| Workflows | List registered workflows |
| Cases | Start, list, and retrieve cases |
| Duties | List, retrieve, claim, complete, and comment on duties |

The sample API uses fixed sample identity values for started and completed cases; production identity and authorization must be supplied by a future integration.

## Run the Cartable

Start the sample API first, then start the Blazor WebAssembly project:

```bash
cd src/MiniBP/MiniBP.Samples.Api
dotnet run

cd ../MiniBP.Samples.Cartable
dotnet run
```

The default development URLs are `http://localhost:5121` for the API and `http://localhost:5220` for the cartable.
The cartable launch profiles do not start a browser automatically; open the URL manually. To debug Blazor client-side code in Rider, select an installed Chromium-based browser in the run configuration.

## Defining a Workflow

Example:

```csharp
var workflow = WorkflowBuilder
    .Create("Approval")
    .StartWith("Start")
    .Then("Review")
    .UserStep("Review", step => step
        .Title("Review request")
        .Form("/reviews/{dutyId}")
        .AssignmentRule(AssignmentRules.Claiming())
        .Priority(10))
    .Then("Done")
    .EndWith("Done")
    .Build();
```

Steps can declare an optional form route with `.Form(...)`, or with `.Form(...)` after `StartWith`/`EndWith` to target the current step. Route tokens such as `{dutyId}` are replaced by the caller when the form is opened, using `WorkflowStepDefinition.GetFormRoute(...)` or equivalent client-side logic. Form routes are UI metadata and do not affect workflow execution.

Register the built definition with `IWorkflowRegistry`, then start cases through `ICaseService`.

## Test Layout

- `WorkflowBuilderTests.cs`: builder validation and manual-transition configuration
- `AssignmentRulesTests.cs`: claiming and cyclic assignment behavior
- `RuntimeTests.cs`: case advancement, duty creation/completion, comments, gateways, and manual transitions
- `TestSupport.cs`: test-only in-memory service provider

Tests use isolated in-memory registries and stores, so they do not depend on external infrastructure.
