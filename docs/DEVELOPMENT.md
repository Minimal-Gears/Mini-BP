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

The SQLite relational persistence test runs by default. SQL Server and PostgreSQL integration tests run when their respective connection strings are configured.

## Run the Sample API

```bash
cd src/MiniBP/MiniBP.Samples.Api
dotnet run
```

In Development mode, OpenAPI and Scalar are available through the host configuration. The sample initializes `MiniBP.Persistence.EntityFrameworkCore` on startup with `InitializeMiniBpDatabaseAsync()`, which applies the shipped migrations on SQL Server and PostgreSQL and creates the tables from the model on SQLite.

Configuration follows the standard ASP.NET Core conventions: the content root is the working directory, and the project uses `Microsoft.NET.Sdk.Web`, which copies `appsettings*.json` to the output folder on build. Run the host from the project directory (or set the working directory of your IDE run configuration to it).

Select the database with `Database:Provider` (`PostgreSQL`, `SqlServer`, or `SQLite`). The tracked `appsettings.json` defines connection strings named `MiniBP_PostgreSQL`, `MiniBP_SqlServer`, and `MiniBP_SQLite`; external database passwords are placeholders. Keep real credentials in user secrets or environment variables:

```bash
cd src/MiniBP/MiniBP.Samples.Api
dotnet user-secrets set "ConnectionStrings:MiniBP_PostgreSQL" "Host=localhost;Port=5432;Database=MiniBP;Username=postgres;Password=<your-password>"
dotnet user-secrets set "ConnectionStrings:MiniBP_SqlServer" "Server=localhost;Database=MiniBp;User Id=sa;Password=<your-password>;TrustServerCertificate=True"
# Environment variable example:
export Database__Provider=SqlServer
export ConnectionStrings__MiniBP_SqlServer="Server=localhost;Database=MiniBp;User Id=sa;Password=<your-password>;TrustServerCertificate=True"
```

User secrets are loaded automatically in the `Development` environment, which is what `dotnet run` uses through `launchSettings.json`. Use environment variables for other environments. The database itself must exist; `Database.MigrateAsync()` creates tables but does not create the database.

## Configure relational persistence

Reference `MiniBP.Persistence.EntityFrameworkCore` and register the EF Core runtime store with the selected provider and connection string:

```csharp
builder.Services.AddMiniBpEntityFrameworkPersistence(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("MiniBP_PostgreSQL")));
```

Use `UseSqlServer(...)` or `UseSqlite(...)` for the other providers. Runtime case data is durable; code-first workflow definitions must still be registered by the host at startup.

Mini-BP owns its tables in a dedicated schema, so it can share a database with a destination application: on SQL Server and PostgreSQL the model applies `HasDefaultSchema("minibp")` and the shipped migration creates that schema. The registration overload takes the schema name, but the shipped migration only creates `minibp`; a host that needs another name generates its own migration with `MINIBP_DESIGN_SCHEMA` set (see below).

```csharp
builder.Services.AddMiniBpEntityFrameworkPersistence(
    options => options.UseSqlServer(connectionString),
    schema: "minibp");
```

The migration history table stays in `__EFMigrationsHistory` in the connection's default schema. Configure the provider to keep it next to the Mini-BP tables:

```csharp
builder.Services.AddMiniBpEntityFrameworkPersistence(options =>
    options.UseSqlServer(connectionString, provider => provider.MigrationsHistoryTable("__MiniBpMigrationsHistory", "minibp")));
```

SQLite has no schemas, so the schema option is ignored there and the schema-qualified migration cannot run. `Database.InitializeMiniBpDatabaseAsync()` (shipped with the persistence package) applies what each provider needs: pending migrations on SQL Server and PostgreSQL, table creation from the model on SQLite.

```csharp
await scope.ServiceProvider.GetRequiredService<MiniBpDbContext>().Database.InitializeMiniBpDatabaseAsync();
```

The registration applies the configured schema to the EF model and keys the model cache by it, so two contexts with different schemas never share a cached model.

## Database Migrations

The persistence library ships EF Core migrations and a design-time factory. Add a migration after changing the model:

```bash
./scripts/add-migration.sh <MigrationName>
```

The script runs `dotnet ef migrations add` against the persistence project and then removes the SQLite design-time store types (`.HasColumnType("TEXT")`, `.HasColumnType("INTEGER")`, ...) from the new migration, its `.Designer.cs`, and `MiniBpDbContextModelSnapshot.cs`. The design-time factory uses SQLite so migrations can be generated without a running database; without that step the snapshot would record provider-specific store types and the same migration could no longer create the schema on SQL Server and PostgreSQL. The shipped migration is schema-qualified: it creates the `minibp` schema and places every table, index, and foreign key in it. `MINIBP_DESIGN_SCHEMA` overrides the schema projected into the design-time model, which is how a host generates a migration for a different schema name.

The sample host applies pending migrations at startup with `InitializeMiniBpDatabaseAsync()`. Databases created before the schema-qualified migration (or before migrations existed) must be recreated, or have their tables moved into the schema and the migration id inserted into `__EFMigrationsHistory` by hand. Because the design-time provider is SQLite, `dotnet ef migrations script` also emits SQLite DDL: run the migration on the target server through `InitializeMiniBpDatabaseAsync()` instead of handing the generated script to a DBA.

The relational persistence test always runs against SQLite. SQL Server and PostgreSQL integration tests apply the shipped migration, verify there are no pending migrations, verify the five tables live in the `minibp` schema, and exercise case, duty, parameter, track, and comment persistence. Set `ConnectionStrings__MiniBP_SqlServer` and `ConnectionStrings__MiniBP_PostgreSQL` to run them:

```bash
cd src/MiniBP
export ConnectionStrings__MiniBP_SqlServer="Server=localhost;Database=MiniBp;User Id=sa;Password=<your-password>;TrustServerCertificate=True"
export ConnectionStrings__MiniBP_PostgreSQL="Host=localhost;Port=5432;Database=MiniBP;Username=postgres;Password=<your-password>"
dotnet test MiniBP.BPMS.Tests
```

The integration tests use existing databases and create uniquely identified records; point them at dedicated test databases, not production databases.

## Pack and publish NuGet packages

`MiniBP.BPMS` and `MiniBP.Persistence.EntityFrameworkCore` publish as `MinimalGears.MiniBP` and `MinimalGears.MiniBP.EntityFrameworkCore`. Both use MinVer. Create a Git tag such as `1.2.3` (no `v` prefix — MinVer ignores `v1.2.3` and keeps producing `0.0.0-alpha.0.<commit height>`) for a stable package version; builds between tags receive a prerelease version. Publish both packages to a Nexus NuGet hosted repository with:

```bash
./scripts/publish-nuget.sh
```

The script prompts for the NuGet repository URL, username, and password, packs both projects in Release mode, then pushes the packages. Credentials are written only to a temporary NuGet configuration file with owner-only permissions and are removed when the script exits. Supply the hosted NuGet repository URL (not a group/proxy URL); ensure the credentials have permission to publish packages.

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

The default development URLs are `http://localhost:5121` for the API and `http://localhost:5220` for the cartable. The cartable launch profiles do not start a browser automatically; open the URL manually. To debug Blazor client-side code in Rider, select an installed Chromium-based browser in the run configuration.

## Cartable Views

A **Cartable** in Mini-BP is the work-management interface for human duties:

- **Inbox**: open duties assigned to the current user only. Unassigned duties appear on the separate Unassigned page.
- **Participated**: duties and cases in which the current user has participated.
- **Unassigned**: duties that no user has claimed or been assigned.
- **Supervisor**: an authorized view for supervisors to watch and search across all duties.

The sample UI exposes Inbox, Participated, Unassigned, and Supervisor as separate sidebar pages, with case history as a supporting view. Participated duties are derived from user IDs in case tracks; Unassigned shows open duties without an assignee; Supervisor searches all duties, including completed ones. The sample API has no authentication or authorization, so its all-duty endpoint and Supervisor page are development-only. A production host must secure cross-user duty queries server-side.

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
- `RelationalPersistenceTests.cs`: migration and relational persistence across configured providers
- `TestSupport.cs`: test-only in-memory service provider

Tests use isolated in-memory registries and stores except for the explicitly configured provider integration tests.
