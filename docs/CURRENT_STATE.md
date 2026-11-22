# Mini-BP Current-State Assessment

As of 2026-11-22, the repository contains a working version 1 implementation of a small workflow engine and a sample API.

## Implemented

- Fluent code-first workflow builder
- Exact-one-start and at-least-one-end validation
- Transition target and gateway validation
- Start, service, gateway, user, and end step types
- Automatic and named manual transitions
- Workflow-level before/after transition hooks
- Before/after duty execution hooks
- Claiming, fixed, conditional, and cyclic assignment rules
- In-memory workflow registry
- In-memory case and duty store
- Case tracking and duty comments
- Minimal API for workflows, cases, and duties
- Loan application example workflow
- 10 passing unit tests
- Blazor WebAssembly cartable with MudBlazor components

## Current Limitations

- Runtime state is process-local and is lost when the application restarts.
- The store and registry have no synchronization around dictionary writes.
- `MiniBP.Infrastructure` has no implementations despite being included in the solution.
- The sample API has no authentication or authorization.
- Case and duty operations expose no durable repository abstraction.
- Workflow builder validation does not check every graph property, such as unreachable steps or cycles.
- Gateway evaluation uses the first matching automatic transition.
- Service and duty hooks are in-process callbacks rather than durable jobs.
- User identity is supplied directly by API request data.
- Cancellation is threaded through public operations, but does not provide durable cancellation semantics.
- The cyclic assignment rule is an in-memory counter and resets with process lifetime.
- `Cancelled` and `Paused` statuses exist, but no public runtime operations implement those transitions.

## Known Architectural Direction

The cleanest next evolution is to introduce persistence and external infrastructure behind the existing service interfaces, while keeping workflow definitions code-first. Before production use, identity, authorization, transactional state updates, concurrency control, and durable execution should be added.
