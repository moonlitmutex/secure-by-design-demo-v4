# Tasks

## 1. Authentication and deny-by-default

- [x] 1.1 Add the demo `X-User-Id` authentication handler (missing, blank or >100 characters = not authenticated), register authentication, set the authorization fallback policy to require an authenticated user, and add `UseAuthentication`/`UseAuthorization`. Verify: `EndpointAuthorizationTests` passes unchanged.
- [x] 1.2 Test: missing, blank and oversized `X-User-Id` get 401 on `POST /tickets`, `GET /tickets` and `GET /tickets/{id}` with no ticket data in the body, and a user id in the body or query string does not authenticate. Verify: the tests fail if the fallback policy or handler check is removed.
- [x] 1.3 Test: the demo header handler accepts a valid `X-User-Id` (existing `TicketApiTests` still pass).

## 2. Owner-scoped access

- [x] 2.1 Rewrite `GET /tickets/{id}` and `GET /tickets` to take the caller from the authenticated user and filter on `OwnerId` in the query (no `FindAsync` then check; remove the "no header lists all" branch). Verify: the tests in 2.2 pass.
- [x] 2.2 Tests: owner can view own ticket; another user's ticket returns 404 with a body identical to the unknown-id 404; list contains only the caller's tickets, newest first; `GET /tickets?ownerId=alice` as bob returns only bob's tickets; a ticket created by alice is absent from bob's list and 404 for bob. Verify: each test fails if the `OwnerId` filter is removed.

## 3. Create ticket: request type, server-set fields, validation

- [x] 3.1 Add `CreateTicketRequest` and `TicketResponse` types and rewrite `POST /tickets` so the server sets id, owner, status `Open` and creation time; stop binding or returning the `Ticket` entity. Verify: existing create test still passes.
- [x] 3.2 Add explicit validation (title required, non-blank, ≤ 200; description required, non-blank, ≤ 2000) returning a generic 400 ProblemDetails with no echo of input. Verify: the tests in 3.3 pass.
- [x] 3.3 Tests: body with `ownerId`, `status`, `id` and `createdAt` yields an `Open` ticket owned by the caller with a new id and current time, and does not overwrite an existing ticket; missing/blank/oversized title or description, malformed JSON, empty body, wrong content type and `"title": 5` all return 400 and create no ticket; exact-limit lengths (200/2000) are accepted; `GET /tickets/abc` returns 404. Verify: each test fails if the matching check is removed.

## 4. Errors and logging

- [x] 4.1 Replace `UseDeveloperExceptionPage` with `AddProblemDetails`, `UseExceptionHandler` and `UseStatusCodePages` in all environments. Verify: the tests in 4.2 pass.
- [x] 4.2 Tests: a request that throws (test-only endpoint added via `WithWebHostBuilder`) returns 500 ProblemDetails without stack trace, exception message or file path, also when the environment is Development; 400 bodies do not contain submitted text; 401 and 404 bodies are generic. Verify: the tests fail if the developer exception page is restored.
- [x] 4.3 Make `SupportNotifier` log only the ticket id and a configured/not-configured flag. Test with a capturing logger that creating a ticket with distinctive description text and a configured key logs neither the text, the title nor the key. Verify: the test fails if content or key is logged.

## 5. Secrets

- [x] 5.1 Remove `Notifications:ApiKey` from `src/SupportTickets/appsettings.json`, add `UserSecretsId` to `SupportTickets.csproj`, and document in `README.md` how to set the key (`dotnet user-secrets set "Notifications:ApiKey" ...` locally, `Notifications__ApiKey` or Key Vault when deployed) and that the previously committed key must be rotated. Verify: the app starts without the key and the README commands run as written.
- [x] 5.2 Tests: committed `appsettings*.json` contain no `ApiKey` value; the old key string appears nowhere under `src/`; the app starts and creates a ticket with no key configured, and with a key supplied via configuration the notifier reports configured. Verify: the tests fail if a key is put back into a settings file.
- [x] 5.3 Run `demo-kit\gate.ps1` (secret scan) if it is the project's pre-commit gate and verify it reports no findings.

## 6. Docs and integration

- [x] 6.1 Update `src/SupportTickets/requests.http` so every request sends `X-User-Id` and add examples for the new 401/404/400 cases. Verify: examples match the specs' status codes.
- [x] 6.2 Run `dotnet test` from the repository root. Verify: all tests pass, and `EndpointAuthorizationTests` passes and is unmodified (`git diff --stat tests/SupportTickets.Tests/EndpointAuthorizationTests.cs` is empty).

## Workflow follow-up

- Rotate the leaked notification API key (owner of the notification service).
- Raise a follow-up work item for container hardening (non-root user, pinned build image tag).
- Archive the change once reviewed so `openspec/specs/support-tickets/spec.md` is updated.
