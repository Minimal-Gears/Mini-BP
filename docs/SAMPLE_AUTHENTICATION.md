# Sample authentication

The sample Cartable uses ASP.NET Core Identity with the configured MiniBP database provider. A person can register and sign in from `/account`; the API exposes Identity bearer-token endpoints at `/auth/register`, `/auth/login`, and `/auth/refresh`. `/auth/me` returns the authenticated user's ID, email, and Supervisor status.

The Cartable keeps access and refresh tokens in memory only. Reloading the browser clears the session and requires the user to sign in again. The API, not the browser, is authoritative: case starts, duty claims and completions, comments, and Inbox queries use the authenticated Identity user ID. Clients must not send a user ID to act as another user.

## Local setup

In Development, ASP.NET Core loads User Secrets because the API project has a `UserSecretsId`. Configure the database connection as described in the Developer Guide, then optionally provision the Supervisor account:

```sh
cd src/MiniBP/MiniBP.Samples.Api
dotnet user-secrets set "BootstrapSupervisor:Email" "supervisor@example.com"
dotnet user-secrets set "BootstrapSupervisor:Password" "<strong-password>"
```

Both `BootstrapSupervisor:Email` and `BootstrapSupervisor:Password` must be set together. On startup, the API creates that account if needed and assigns it the `Supervisor` role. Keep these credentials in a secret store outside Development; do not commit them to configuration files. If these settings are omitted, users can still register but no Supervisor account is provisioned.

Newly registered accounts receive the `User` role claim when they authenticate. The API requires authentication for Cartable operations and applies role-based authorization to Supervisor views. In particular, only Supervisors can list or claim `ManagerApproval` duties. The Inbox contains only open duties assigned to the signed-in user; unassigned work is returned separately.

Identity migrations use a separate `__SampleIdentityMigrationsHistory` table so they do not conflict with the workflow persistence migrations. SQLite-backed integration tests exercise registration, login, authenticated user IDs, Supervisor access, and ManagerApproval restrictions.

This is the sample application's local-account foundation, not a complete production identity deployment. Review deployment-specific credential storage, account recovery and verification, token lifetime, HTTPS, and operational policies before exposing it publicly.

Use the latest supported .NET 10 servicing runtime in deployed environments; the Identity and OpenAPI package references are pinned to patched servicing versions, but package updates do not replace the host's shared runtime.
