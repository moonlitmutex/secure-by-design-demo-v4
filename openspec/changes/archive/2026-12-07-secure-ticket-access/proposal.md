# Proposal

Implements work item **1002 · Secure the support tickets API** (`docs/work-items/1002-secure-ticket-access.md`), following the team rules in `.github/copilot-instructions.md`.

## Why

The support tickets API (work item 1001) was built from a functional spec only. Reading the current code (`src/SupportTickets/Program.cs`) shows it does not meet the team security baseline:

- `GET /tickets/{id}` returns any ticket to anyone, with or without a caller.
- `GET /tickets` returns **all** tickets when `X-User-Id` is missing or blank.
- `POST /tickets` binds the `Ticket` entity directly, so a client can set `ownerId`, `status`, `createdAt` and `id`. There is no validation or length bound.
- `app.UseDeveloperExceptionPage()` is on in every environment, so failures return stack traces.
- The notification API key is committed in `src/SupportTickets/appsettings.json`.
- No authorization is configured, so `EndpointAuthorizationTests` fails.

The API is about to be used beyond the pilot, so these must be fixed first.

## What Changes

- Add a demo-only authentication handler that identifies the caller from `X-User-Id`, and an authorization fallback policy that requires an authenticated user. Missing or blank identity → 401. No endpoint is anonymous.
- Make every ticket read and write owner-scoped. A ticket the caller does not own is answered with 404, the same as a ticket that does not exist.
- Bind `POST /tickets` to a dedicated request type (title and description only). The server sets id, owner, status `Open` and creation time.
- Validate and bound request input (required, maximum lengths). Invalid or malformed input → 400 with a generic ProblemDetails body that does not echo the input.
- Replace the developer exception page with `AddProblemDetails` + `UseExceptionHandler` in every environment. No stack traces in any response.
- Remove the notification API key from `appsettings.json`; read `Notifications:ApiKey` from user-secrets (local) or environment variables / Azure Key Vault (deployed). Never log the key or request bodies.
- Add tests that fail if any of these requirements is violated. `EndpointAuthorizationTests` is kept unchanged and must pass.

No breaking change for well-behaved clients that send `X-User-Id`, `title` and `description`. Clients that relied on the old behaviour (no header, or setting owner/status in the body) are now rejected or ignored — this is the intent.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `support-tickets`: caller identity becomes mandatory; view/list/create become owner-scoped and validated; error handling and secret handling requirements are added. Delta: `specs/support-tickets/spec.md`.

## Security

Answers to the six questions, from the current code and the feature. Each is turned into requirements with WHEN/THEN scenarios (including abuse cases) in the delta spec.

### 1. Who may see or change each record?

- Today: anyone can read any ticket by id; an empty `X-User-Id` lists everyone's tickets; the owner can be chosen by the client.
- Required: only an authenticated caller, and only for tickets whose `OwnerId` equals the caller's id. There is no ability to update or delete tickets today, and none is added. Roles (e.g. support agents seeing all tickets) are out of scope.
- Not owned → **404** (not 403), identical to "does not exist". Not authenticated → **401**.

### 2. What data is handled, and how sensitive is it?

- Ticket `Title` and `Description`: free text written by customers; may contain personal or business-confidential details → treat as **confidential**, return only to the owner, never log.
- `OwnerId`: user identifier from `X-User-Id` → personal identifier, returned only to its owner.
- `Id`, `Status`, `CreatedAt`: low sensitivity.
- Notification API key: **secret** (see question 5).

### 3. What input is allowed, and what must the client never set?

- `POST /tickets` body: `title` (required, non-blank, max 200 characters) and `description` (required, non-blank, max 2000 characters). Bounds are assumptions to confirm in review.
- `X-User-Id`: non-blank, max 100 characters. Anything else counts as not authenticated.
- `{id}` route values must be integers (existing `:int` constraint).
- The client must never set `id`, `ownerId`, `status` or `createdAt`. Such properties in the body are ignored; the server assigns them.

### 4. What happens on failure (status codes, error bodies, logging)?

| Situation | Status | Body |
|---|---|---|
| Missing/blank/oversized `X-User-Id` | 401 | ProblemDetails, generic |
| Ticket not found or not owned | 404 | ProblemDetails, generic, identical for both |
| Missing/blank/oversized field, malformed JSON, wrong types | 400 | ProblemDetails, generic, does not echo input |
| Unhandled exception | 500 | ProblemDetails, generic, no stack trace or exception message |

`AddProblemDetails` and `UseExceptionHandler` are used in every environment; the developer exception page is removed. Logs contain ids and outcomes only — never request bodies, titles, descriptions or the API key.

### 5. Which secrets are needed, and where are they stored?

- One secret: `Notifications:ApiKey` for the notification service. It is currently committed in `appsettings.json` (and therefore in git history).
- New: removed from all `appsettings*.json`; supplied via user-secrets locally and environment variable `Notifications__ApiKey` or Azure Key Vault when deployed. If it is absent the stub still runs and logs only that no key is configured.
- The already-committed key must be treated as compromised and **rotated** by whoever owns the notification service; removing it from the file does not undo exposure.
- The SQLite connection string (`Data Source=tickets.db`) contains no credentials and may stay in configuration.

### 6. Which new packages are needed, and why?

None. Authentication handler, authorization fallback policy, ProblemDetails, exception handler and user-secrets are all built into .NET 10 / ASP.NET Core. Validation is done with simple explicit checks instead of a validation package.

## Work item acceptance criteria covered

From 1002:

- "Every endpoint requires an identified caller; requests without one are rejected."
- "A caller can see and change only their own tickets."
- "Only the fields a client should set are accepted; everything else is set by the server."
- "Request input is validated and bounded."
- "Errors never expose internal details such as stack traces."
- "No secrets in source code or configuration files."
- "`EndpointAuthorizationTests` passes, and every security requirement has a test."

## Out of scope

From the work item:

- A real identity provider: `X-User-Id` stays the demo identity.
- Roles (for example support agents who see all tickets).
- Base-image versions and patch levels.

Additional gaps, listed so they are explicit (not addressed here):

- Container hardening in `src/SupportTickets/Dockerfile`: it currently runs as root and the build stage uses the floating `sdk:10.0` tag. The team rules require a non-root user and pinned tags; this should be a follow-up work item.
- Rotating the leaked notification API key and purging git history (operational action, not code).
- Rate limiting, request-body size limits, and audit logging.
- Update and delete endpoints (they do not exist).

## Impact

- Code: `src/SupportTickets/Program.cs` (auth, endpoints, request/response types, error handling), `src/SupportTickets/appsettings.json` (key removed), `src/SupportTickets/SupportTickets.csproj` (`UserSecretsId`), `src/SupportTickets/requests.http` (examples).
- Tests: `tests/SupportTickets.Tests/` — new security tests; `EndpointAuthorizationTests` untouched.
- Specs: `openspec/specs/support-tickets/spec.md` updated on archive.
- API: stricter behaviour (401/404/400 responses) for requests that previously succeeded insecurely.
- Dependencies: none added.
- Operations: deployments must now provide `Notifications__ApiKey` via environment or Key Vault.
