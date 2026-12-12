# Mini-BP Production Readiness and Client Integration Roadmap

## Purpose

This roadmap defines the work required to make Mini-BP a production-ready, reusable workflow engine and then integrate it as the work-routing engine for a client application's task inbox (cartable).

The target is a lightweight BPMS for .NET applications, not a general-purpose enterprise BPM suite. Workflow definitions stay code-first. Mini-BP owns workflow execution state, work assignment, and workflow history. The destination application's domain model remains authoritative for business facts and business decisions.

## Cartable definition

A **Cartable** is the complete work-management interface for a user's duties. It includes:

- **Inbox**: open duties assigned to the user only. Unassigned duties belong in the separate Unassigned view.
- **Participated**: duties and cases in which the user has participated.
- **Unassigned**: duties that do not have an assignee.
- **Supervisor**: an authorized view for supervisors to watch and search across all duties.

The host application must implement identity, role/permission policy, and cross-duty queries for the Participated, Unassigned, and Supervisor views. A Supervisor view must never expose duties without server-side authorization.

## Target architecture and decisions

- **Workflow definitions:** registered by the host in code. Persist a definition/version identifier on each case so running cases can continue against a deliberate version after deployment.
- **Runtime state:** cases, duties, parameters, execution records, assignments, and comments are durable relational data.
- **Identity:** hosts provide the authenticated actor identity. Mini-BP must not trust a `UserId` supplied by an anonymous or untrusted client.
- **Authorization:** the host remains responsible for authentication, roles, and business authorization. Mini-BP exposes the actor and operation context needed for the host to enforce them consistently.
- **Automatic work:** automatic steps must be recoverable after process failure. External side effects are at-least-once unless the integration is idempotent; do not claim exactly-once execution across a database and a remote service.
- **Destination persistence:** runtime tables may share a destination application's relational database, but should be isolated in a dedicated schema with explicit migration ownership. A separate database is also possible when the destination's operational needs call for it.
- **Destination business state:** existing aggregates, repositories, and application commands remain the source of truth. A duty is a human-work projection/orchestration item, not a second authoritative business status.
- **Work items:** Track both people's tasks and automated work. Show people's tasks in the cartable inbox; put automated work in a separate system queue.

## Delivery order

The phases are ordered by dependency. A later phase should not be treated as production-ready until its exit criteria are met.

### Phase 0 — Define runtime contracts and compatibility

**Implementation steps**

1. Write down supported lifecycle transitions for cases and duties, including what happens on invalid or repeated operations.
2. Decide the gateway contract: behavior when no automatic condition matches, when multiple conditions match, and whether definition order is significant.
3. Decide workflow-definition compatibility: identify the workflow name and version on each case and define how a deployment handles cases created by an older version.
4. Define flow-parameter serialization rules, supported CLR values, null handling, and how persisted values are read after a package upgrade.
5. Define extension points for host-supplied identity, authorization, logging, clocks, and external work execution without adding a dependency from the core package to ASP.NET Core.
6. Record these choices in architecture documentation and turn each into tests or an explicit non-goal.

**Exit criteria**

- Core lifecycle, definition-version, gateway, identity, and parameter behaviors have unambiguous contracts.
- Public API compatibility policy and package versioning expectations are documented.

### Phase 1 — Correct workflow and duty semantics

**Implementation steps**

1. Extend builder validation to catch malformed definitions: duplicate or blank names, invalid source/target references, invalid transitions, unreachable steps, and paths that cannot reach an end step.
2. Keep intentional loops possible only with a documented execution bound or other protection against an automatic infinite loop.
3. Require valid automatic gateway behavior and reject ambiguous configurations where the selected transition would be unclear.
4. Validate manual transition names and targets, and reject a completion request that selects a transition not available from the active user step.
5. Define and enforce legal case/duty state transitions, including duplicate start, claim, completion, and comment operations.
6. Add focused unit tests for each accepted and rejected definition and lifecycle transition.

**Exit criteria**

- Invalid definitions fail at registration/build time with actionable errors rather than at runtime.
- All legal transitions have tests, and duplicate/illegal operations have predictable error contracts.

### Phase 2 — Correct parameter persistence and data access

**Implementation steps**

1. Replace untyped `object` round-tripping that changes CLR values into `JsonElement` with a documented typed serialization strategy.
2. Add round-trip tests for strings, booleans, integer and decimal numbers, dates/times, nulls, nested objects, and collections supported by the contract.
3. Add database indexes for inbox filtering, case/duty lookup, assignments, status, and chronological history based on measured query patterns.
4. Add paginated and filterable inbox/history query contracts; avoid loading every case, duty, track, and comment to display a page.
5. Add configurable retention/archival guidance for completed cases and tracks; do not delete audit data implicitly.
6. Verify all supported providers apply migrations and execute the same behavioral contract.

**Exit criteria**

- Persisted parameters retain their documented types across a new process/scope.
- Inbox queries are bounded and indexed, with pagination covered by tests.
- SQLite, SQL Server, and PostgreSQL migration/persistence checks pass where configured.

### Phase 3 — Concurrency-safe assignment and duty execution

**Implementation steps**

1. Add optimistic concurrency to case and duty records and define how stale writes surface to API hosts.
2. Make claiming atomic so two users/processes cannot both successfully claim the same unassigned duty.
3. Make completion atomic so a duty/case cannot advance twice under concurrent requests.
4. Add database constraints for invariants such as one active duty for a case/step, if that invariant is confirmed for supported workflow loops.
5. Replace the in-memory cyclic assignment counter with a durable, concurrency-safe assignment strategy, or clearly limit cyclic assignment to host-provided durable implementations.
6. Test simultaneous claims/completions against a relational provider and assert exactly one operation wins with a clear conflict result.

**Exit criteria**

- Competing workers cannot silently overwrite one another or produce duplicate transitions.
- Assignment remains correct after host restarts and across multiple application instances.
- Conflict responses are documented for host/UI handling.

### Phase 4 — Durable automatic execution and recovery

**Implementation steps**

1. Separate user-request transactions from automatic/service-step execution so a remote call is not accidentally represented as an atomic operation with a local database transaction.
2. Represent automatic/internal operations as system-owned duties (or an equivalent first-class work-item type) with pending, running, succeeded, failed/retryable, and terminally failed states; include attempts, timestamps, and failure details appropriate for operations.
3. Persist intent before executing automatic work, then persist its outcome and next transition. Support recovery of abandoned work after a process crash.
4. Add leases or equivalent ownership so multiple workers can safely process system-owned work without running the same item concurrently.
5. Define retry/backoff, maximum attempts, operational visibility, and a safe authorized manual retry mechanism.
6. Require external handlers to use idempotency keys or document their at-least-once behavior. Provide a host-neutral idempotency/correlation context.
7. Define and implement pause, resume, and cancel semantics; reject transitions that are not valid for the current state.
8. Add crash/restart tests at each boundary: before execution, during execution, after external success but before local acknowledgement, and after transition persistence.

**Exit criteria**

- A restarted host can find and resume abandoned eligible system work without losing or duplicating workflow state.
- Retries and partial failures are visible and deterministic.
- Human duties and system-owned duties have separate query/queue semantics; system work cannot be claimed or completed as if it were a human decision.
- No documentation or API claims exactly-once remote side effects.

### Phase 5 — Secure host integration and production persistence

**Implementation steps**

1. Remove trust in sample request bodies for actor identity. Resolve actors from an authenticated host-provided identity adapter.
2. Define host integration contracts for authorizing case visibility, inbox access, duty claim, comments, completion, and administrative retry.
3. Add authorization tests proving an actor cannot claim, read, comment on, or complete another user's restricted work unless host policy permits it.
4. Make the EF persistence schema configurable and prove Mini-BP tables can coexist in a dedicated schema of an existing relational database.
5. Define package migration ownership. Hosts must be able to apply migrations deliberately; package registration must not unexpectedly migrate a production database.
6. Test migration from the current schema to the production schema, repeat migration/application behavior, and upgrade compatibility with existing cases.
7. Add structured diagnostics for case/duty correlation, execution attempts, concurrency conflicts, recovery, and failures without logging sensitive parameter values by default.
8. Document configuration, deployment, backup/restore, migration, monitoring, retention, and supported database/provider versions.

**Exit criteria**

- Sample and host integrations authenticate actor identity and enforce authorization server-side.
- Dedicated-schema deployment is supported with explicit and repeatable migrations.
- Existing persisted data has a documented upgrade path.

### Phase 6 — Production-quality API and sample cartable

**Implementation steps**

1. Define stable API request/response and error contracts for cases, the human inbox, the system operational queue, claims, comments, completion, conflicts, and retries.
2. Add validation, pagination, sorting/filtering, cancellation, and consistent problem responses to the sample API.
3. Add authentication/authorization to the sample host or provide a clearly isolated development identity provider that cannot be mistaken for production security.
4. Update the Blazor sample to use the authenticated actor, show human duties in the user cartable and system-owned duties in a separate authorized operational view, and show assignment/conflict/retry states.
5. Add end-to-end tests for API authorization, cartable visibility, task actions, and recovery/error presentation.
6. Keep the sample useful as a reference host rather than implying it is a production deployment template without configuration.

**Exit criteria**

- API and sample behavior exercise the production contracts and do not rely on client-selected identities.
- The human cartable displays only actionable human duties the current actor is allowed to see; system-owned duties appear only in the separately authorized operational queue.

### Phase 7 — Release MiniBP as a reusable engine

**Implementation steps**

1. Run the full solution build and test suites, plus relational-provider integration, concurrency, restart/recovery, migration-upgrade, and API authorization tests.
2. Review public API compatibility and package dependency/provider compatibility.
3. Update README, architecture, developer guide, and current-state documentation to match implemented behavior and limitations.
4. Pack and inspect both `MinimalGears.MiniBP` and `MinimalGears.MiniBP.EntityFrameworkCore`; verify package contents, migration availability, dependency metadata, and version.
5. Publish a prerelease to the designated feed and validate consumption from a clean sample/host project.
6. Publish a stable release only after the release checklist passes; record supported configuration and upgrade notes.

**Exit criteria**

- A clean consumer can install the published packages, configure relational persistence, register a versioned workflow, authenticate actors through its host, and recover work after restart.
- Release notes accurately describe constraints and upgrade behavior.

### Phase 8 — Destination project integration foundation

**Implementation steps**

1. Add MiniBP package references to appropriate destination projects, preserving that application's dependency direction. The infrastructure layer owns EF persistence registration; the API/host layer owns identity and authorization integration.
2. Choose persistence topology with the destination team. If runtime data shares an existing relational database, isolate it in a dedicated schema and establish explicit migration ownership and deployment order.
3. Register code-first destination workflows at startup and persist workflow name/version and a unique business correlation key on each case.
4. Map the destination identity provider's stable subject to a MiniBP actor id; map permissions through the destination application's existing authorization policies.
5. Add a destination adapter that starts/correlates cases idempotently for eligible domain records.
6. Ensure case creation cannot be silently lost when a domain record is committed: use a transactional outbox if suitable, or a durable reconciliation process with a uniqueness constraint and monitoring.
7. Add secured cartable APIs through the destination application's established API/contracts/application patterns.
8. Add integration tests for migration, claims/roles, correlation, duplicate events, and unauthorized access.

**Exit criteria**

- A domain work item can be correlated with at most one intended MiniBP case, including after duplicate delivery or restart.
- Cartable APIs derive identity from the authenticated request and honor the destination application's policies.
- Runtime tables are isolated from existing destination tables when a shared database is used.

### Phase 9 — First destination workflow pilot

**Implementation steps**

1. Select one bounded human decision process with a domain owner, clear eligibility rules, and an existing authoritative command/API.
2. Define a code-first workflow with a human review duty and explicit outcomes; do not duplicate authoritative business status in workflow parameters.
3. Create/correlate work only for eligible domain records and load current details from the destination's existing query service when rendering the task.
4. Build a cartable page showing actionable work first, with links/forms integrated into the destination application's existing experience.
5. Keep the existing domain command/API authoritative for the decision.
6. Apply existing destination authorization policies to inbox visibility and completion actions.
7. Handle partial success: if the domain command succeeds but duty completion/persistence fails, retry/reconciliation must observe the authoritative domain state and finish or close the corresponding workflow work without repeating unsafe side effects.
8. Handle domain-operation failure by leaving the domain item eligible and the work item actionable, with error details suitable for retry and support.
9. Add end-to-end tests for duplicate event delivery, concurrent claims, remote dependency failure where applicable, domain-success/workflow-failure, and subsequent retry/reconciliation.
10. Run a limited operational pilot, monitor stuck/orphan cases and completion latency, then review before broader rollout.

**Exit criteria**

- Every eligible domain item appears exactly once as actionable cartable work after event delivery/reconciliation.
- Completion uses the existing domain command/API and policies.
- Failed domain operations leave the task retryable without changing authoritative business state.
- Successful domain actions cannot be duplicated by retrying workflow completion.
- No orphaned or contradictory case/duty remains after the documented recovery process.

### Phase 10 — Incremental destination rollout

**Implementation steps**

1. Select each next human decision workflow using a short domain review; require an owner, actor policy, correlation key, completion command/API, and recovery strategy.
2. Onboard additional review or approval processes only when they represent human work not already adequately surfaced.
3. Represent automated callbacks and system-only operations as system-owned work when they participate in a workflow; keep them out of the human duty inbox.
4. Add dashboards/alerts and an operational queue for pending/failed system work, overdue human duties, orphaned cases, retry counts, and correlation mismatches.
5. Review user feedback and operational metrics before onboarding each additional workflow.

**Exit criteria**

- Each onboarded flow has an explicit domain owner, access policy, idempotent completion/recovery path, and end-to-end tests.
- The cartable remains a unified entry point rather than a second source of business truth.

## Cross-cutting test and release checklist

- [ ] Builder rejects invalid/unreachable definitions and handles intentional loops safely.
- [ ] All case/duty transitions, duplicate operations, and gateway outcomes have unit tests.
- [ ] Parameter types round-trip across persisted scopes and process restarts.
- [ ] SQLite, SQL Server, and PostgreSQL migrations and persistence are covered for supported providers.
- [ ] Concurrent claim/completion tests prove no lost updates or duplicate transitions.
- [ ] Automatic work survives process interruption at every persistence/side-effect boundary.
- [ ] Retry behavior is idempotent or explicitly documented as at-least-once.
- [ ] Identity and authorization tests cover human inbox, system operational queue, case details, claim, comment, complete, and retry.
- [ ] Dedicated-schema migration and upgrade tests pass for each supported provider where applicable.
- [ ] Sample API/cartable uses authenticated identity and production error contracts.
- [ ] Destination case creation/correlation survives duplicate events and can reconcile missed starts.
- [ ] The first destination pilot covers partial success, domain-success/workflow-failure, and recovery.
- [ ] NuGet packages are validated from a clean consumer project before stable publication.
- [ ] README, architecture, developer guide, current-state assessment, and release notes are current.

## Non-goals for the first production release

- Visual workflow designer or runtime-persisted executable definitions.
- General multi-tenant identity/authorization policy beyond host integration contracts.
- Exactly-once guarantees for external side effects across independent systems.
- Replacing destination domain models or all existing pages/endpoints with BPMS state.
- Mixing system-owned automated work into the human duty inbox or allowing it to be claimed/completed as a human decision.
- Broad workflow features without a concrete use case and tests.
