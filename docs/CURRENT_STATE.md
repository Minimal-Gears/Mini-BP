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
- Optional per-step form routes exposed with workflow definitions
- Claiming, fixed, conditional, and cyclic assignment rules
- In-memory workflow registry
- In-memory case and duty store
- EF Core relational runtime persistence for SQL Server, PostgreSQL, and SQLite
- EF Core migrations and a design-time factory in the persistence library
- Schema-qualified persistence: Mini-BP tables live in the configurable `minibp` schema on SQL Server and PostgreSQL, so they can share a destination application's database (SQLite has no schemas and creates the tables from the model)
- Case tracking and duty comments
- Minimal API for workflows, cases, and duties
- Loan application example workflow
- 14 passing unit and relational persistence tests
- Blazor WebAssembly cartable with MudBlazor components

## Cartable Scope

In Mini-BP, a **Cartable** includes an **Inbox** containing only open duties assigned to that user, a **Participated** page for work and cases the user has participated in, an **Unassigned** page for duties awaiting assignment, and a supervisor-only view for watching and searching all duties.

The sample UI now provides sidebar pages for Inbox, Participated, Unassigned, and Supervisor, plus case history. The Supervisor page searches across all duties, including completed duties. The sample API has no authentication or authorization, so its Supervisor page and all-duties endpoint are development examples only and must be protected by the host before production use.

## Current Limitations

- The sample API uses PostgreSQL persistence, while the in-memory store remains available for tests.
- Workflow definitions and executable callbacks remain code-first and are not persisted.
- The shipped migration is provider-agnostic and schema-qualified with the `minibp` schema; landing in another schema name requires the host to generate its own migration (`MINIBP_DESIGN_SCHEMA`). SQLite databases are created from the model (`EnsureCreated`) because SQLite cannot run the schema-qualified migration.
- The sample API has no authentication or authorization.
- The in-memory store and workflow registry do not provide synchronization; EF operations use transactions but do not yet detect conflicting updates across processes.
- Workflow builder validation does not check every graph property, such as unreachable steps or cycles.
- Gateway evaluation uses the first matching automatic transition.
- Service and duty hooks are in-process callbacks rather than durable jobs.
- User identity is supplied directly by API request data.
- Cancellation is threaded through public operations, but does not provide durable cancellation semantics.
- The cyclic assignment rule is an in-memory counter and resets with process lifetime.
- `Cancelled` and `Paused` statuses exist, but no public runtime operations implement those transitions.

## Known Architectural Direction

Workflow definitions remain code-first while runtime persistence is provider-neutral behind `IRuntimeStore`. Before production use, identity, authorization, migration management, cross-process concurrency control, and durable execution should be added.
