# Mini-BP

Mini-BP is a lightweight, code-first workflow engine for .NET applications. It focuses on sequential process execution, a task inbox (cartable), and a fluent API for defining workflows in C#.

## Cartable definition

A **Cartable** in Mini-BP is a work-management system that gives users access to human duties:

- **Inbox**: duties assigned to the user or available for that user to work on.
- **Participated**: duties and cases in which the user has participated.
- **Unassigned**: duties that have not yet been assigned to a user.
- **Supervisor**: an authorized supervisor view used to watch and search across all duties.

The Supervisor view is restricted to users with the appropriate authorization. The sample application's current Cartable UI provides an inbox-style view and case history; Participated, Unassigned, and Supervisor views are documentation concepts for future or host-specific implementations until separate APIs and authorization are added.

## Documentation

- [Project overview](docs/PROJECT_OVERVIEW.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Developer guide](docs/DEVELOPMENT.md)
- [Current-state assessment](docs/CURRENT_STATE.md)
- [Production readiness and client integration roadmap](docs/PRODUCTION_ROADMAP.md)

## Features

- Code-first workflow definition with `WorkflowBuilder`
- Optional form routes on steps for UI navigation
- Sequential execution for start, service, gateway, user, and end steps
- Case runtime with duties, comments, and execution tracks
- EF Core persistence for SQL Server, PostgreSQL, and SQLite with shipped migrations
- Assignment rules for claiming, fixed users, conditional routing, and cyclic assignment
- Minimal sample API for starting cases and working a cartable

## Technology

- C#
- .NET 10
- Minimal API sample host

## Use Cases

Mini-BP is suitable for:
- Embedding workflow automation into existing .NET applications
- Building lightweight approval and routing processes
- Prototyping BPMS concepts without a full enterprise stack

## Project Structure

- `src/MiniBP/MiniBP.BPMS`: Core workflow abstractions, builder, runtime, and services
- `src/MiniBP/MiniBP.Infrastructure`: Placeholder for non-persistence infrastructure integrations
- `src/MiniBP/MiniBP.Persistence.EntityFrameworkCore`: Relational runtime persistence
- `src/MiniBP/MiniBP.Samples.Api`: Sample API and example `LoanApplication` workflow
- `src/MiniBP/MiniBP.Samples.Cartable`: Blazor WebAssembly cartable UI using MudBlazor

## Sample Workflow

The sample host registers a `LoanApplication` workflow:

- `SubmitApplication` creates a claimable duty
- `InitialAssessment` computes whether manager approval is required
- `AmountGateway` routes the case
- `ManagerApproval` creates a cyclically assigned duty
- `Archive` and `Rejected` end the case

The sample API uses PostgreSQL persistence. Workflow definitions remain code-first and are registered when the application starts; case state, parameters, tracks, duties, and comments are stored relationally.
