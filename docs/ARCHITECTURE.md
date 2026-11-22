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
  v
In-memory workflow registry and runtime store
```

The sample API directly registers `MiniBP.BPMS.Abstractions` implementations. There is no persistence or external infrastructure implementation in the current state.

## Workflow Definition

`WorkflowBuilder` creates immutable workflow definitions containing:

- Exactly one start step
- At least one end step
- Named, typed steps
- Automatic and manual transitions
- Optional workflow and duty hooks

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

The in-memory store contains dictionaries for:

- `CaseInstance` records
- `Duty` records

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
