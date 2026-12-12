# Mini-BP Architecture

## High-Level Structure

```text
Minimal API host
  |
  | registers workflows and exposes cases/duties
  v
MiniBP.BPMS public services
  |
  +-- IWorkflowRegistry
  +-- ICaseService
  +-- IDutyService
  |
IRuntimeStore
  |
  +-- In-memory store
  +-- EF Core relational store
```

`IWorkflowRegistry` keeps executable workflow definitions in the application. Runtime data is accessed through the storage-neutral `IRuntimeStore` transaction/session contract. The EF Core project implements that contract and maps cases, parameters, tracks, duties, and comments into relational tables.

## Cartable

A **Cartable** is the work-management layer presented to users for duties created by workflow execution. It includes:

- **Inbox**: open duties assigned to the current user only.
- **Participated**: duties and cases where the current user has taken part.
- **Unassigned**: open duties that do not have an assignee.
- **Supervisor**: an authorized, cross-system view for supervisors to watch and search all duties.

The inbox query returns only open duties assigned to the requested user. The sample API also supplies all-duty queries for the Participated, Unassigned, and Supervisor screens; Participated is determined from case track actors, and Unassigned filters open duties without an assignee. Supervisor access must be enforced by the host application. Mini-BP core services do not provide authorization policy, so the sample's all-duty endpoint is not suitable for production without host security.

The EF Core persistence project supports SQL Server, PostgreSQL, and SQLite. Applications select the provider through EF Core options at registration time. Workflow definitions are not serialized: callbacks, assignment rules, and conditions remain code-first and must be registered by the host after startup. The persistence library ships EF Core migrations and a design-time factory; the host applies pending migrations at startup.

## Workflow Definition

`WorkflowBuilder` creates immutable workflow definitions containing:

- Exactly one start step
- At least one end step
- Named, typed steps
- Optional per-step form routes
- Automatic and manual transitions
- Optional workflow and duty hooks

Steps may declare a UI form route with `.Form("/path/{dutyId}")`. The route is stored on `WorkflowStepDefinition.FormRoute`, exposed alongside the workflow definition, and can be resolved with `GetFormRoute(routeValues)`. Form routes are UI metadata; the runtime does not use them during execution.

Supported step types are:

| Type | Behavior |
|---|---|
| `Start` | Entered once when a case starts |
| `Service` | Executes a configured asynchronous action, then transitions automatically |
| `Gateway` | Selects the first matching automatic transition |
| `User` | Creates or reuses an open duty and pauses case execution |
| `End` | Marks the case complete |

Gateway transitions are automatic and are selected in definition order by condition. Manual transitions are selected only by name when completing a duty.

## Runtime Flow

Starting a case:

1. The registry resolves the workflow.
2. A `CaseInstance` is created in `Draft` status.
3. `FlowParameters` are copied from the request.
4. `AdvanceUntilWaitStateAsync` traverses start, service, and gateway steps.
5. Execution stops at a user step in `ToDo` status or completes at an end step in `Done` status.

Completing a duty:

1. The duty is validated against its assignee.
2. The completed-by user and optional comment are recorded.
3. Request parameters are copied into case flow parameters.
4. Step hooks run.
5. The selected transition is applied.
6. Execution advances until the next duty or end step.

## Data Model

The runtime store persists:

- Case records and flow parameters
- Execution tracks
- Duty records and comments

The in-memory runtime store remains available for tests and applications that do not need durable state. The storage contract is separate from EF Core so a non-relational implementation can be added without changing workflow execution services.

Cases contain:

- Workflow name and current step
- Status
- Flow parameters
- Execution tracks
- Creation and completion timestamps

Duties contain:

- Case and step identifiers
- Title and priority
- Optional assignee
- Comments
- Completion state

Tracks cover case starts, step changes, duty creation/claims/completion, comments, parameter changes, and case completion.

## Assignment

Built-in assignment rules are:

- **Claiming**: no initial assignee
- **Fixed**: one configured user
- **Conditional**: resolver receives the assignment context
- **Cyclic**: round-robin across a configured user list

The cyclic implementation uses a shared incrementing index and is thread-safe for index updates.
