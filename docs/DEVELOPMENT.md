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
The sample uses a local SQLite database (`minibp.db`) and creates its schema on startup for demonstration. Production applications should manage schema changes with EF Core migrations.

## Configure relational persistence

Reference `MiniBP.Persistence.EntityFrameworkCore` and register the EF Core runtime store with the provider and connection string of your choice:

```csharp
builder.Services.AddMiniBpEntityFrameworkPersistence(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("MiniBP")));
```

Use `UseSqlServer(...)` or `UseSqlite(...)` in the same registration callback for those providers. Runtime case data is durable; code-first workflow definitions must still be registered by the host at startup.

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
