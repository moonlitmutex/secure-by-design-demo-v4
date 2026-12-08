# Design

## Context

Current state (`src/SupportTickets/Program.cs`, single file): the `Ticket` EF entity is bound straight from request bodies and returned directly, there is no authentication or authorization, `X-User-Id` is read ad hoc in two endpoints, and `UseDeveloperExceptionPage` is always on. `appsettings.json` holds the notification key. Tests share one SQLite file (`tickets.db`) and run serially. See proposal.md for motivation and the Security section for the six answers; specs hold the requirements.

## Goals / Non-Goals

**Goals:**
- Meet every item in the proposal's covered acceptance criteria using built-in ASP.NET Core features only.
- Make "forgot to protect an endpoint" fail safe (deny by default) and fail the build (`EndpointAuthorizationTests`).

**Non-Goals:**
- A real identity provider, roles, update/delete endpoints, rate limiting, body-size limits, container hardening (see proposal Out of scope).
- Splitting `Program.cs` into many files; small additions are fine.

## Decisions

1. **Demo authentication handler + fallback policy.** Add an `AuthenticationHandler` (scheme `DemoHeader`) that reads `X-User-Id`; trimmed value non-empty and ≤ 100 characters → authenticated principal with that value as `NameIdentifier`; otherwise `NoResult`. Call `AddAuthentication(...)`, `AddAuthorization(o => o.FallbackPolicy = RequireAuthenticatedUser)`, `UseAuthentication()`, `UseAuthorization()`. Unauthenticated requests get 401 via the default challenge. The handler is documented as demo-only. No `.AllowAnonymous()` anywhere, so the `AllowedAnonymous` list in `EndpointAuthorizationTests` stays empty and the test is unchanged.
   *Alternatives:* check the header inside each endpoint (easy to forget, which is the current bug); `RequireAuthorization()` per endpoint (still allows forgetting on new endpoints); a JWT package (out of scope, new dependency).

2. **Identity only from `ClaimsPrincipal`.** Endpoints take `ClaimsPrincipal user` and read the id from it. Nothing reads owner ids from bodies or query strings.

3. **Owner-scoped queries.** `GET /tickets/{id}` uses `db.Tickets.Where(t => t.Id == id && t.OwnerId == userId)`, so "not found" and "not yours" are the same code path and the same 404. `GET /tickets` always filters on `OwnerId == userId` (the "no header lists everything" branch is removed). Do not use `FindAsync` followed by an owner check.
   *Alternative:* 403 for foreign tickets — rejected because it confirms the ticket exists.

4. **Dedicated request/response types.** `CreateTicketRequest(string? Title, string? Description)` and `TicketResponse(Id, Title, Description, Status, OwnerId, CreatedAt)`. The endpoint builds the `Ticket` entity itself: `Status = Open`, `OwnerId = caller`, `CreatedAt = UtcNow`, id left to the database. Extra JSON properties are ignored by System.Text.Json (they never reach the entity). The response keeps the current JSON shape so existing clients and tests keep working. Entities are no longer bound or returned.
   *Alternative:* reject unknown properties with `UnmappedMemberHandling.Disallow` — stricter, but the spec chose "ignored"; it would also turn harmless client extras into 400s.

5. **Validation by explicit checks.** A small static `Validate` helper returns a bool: `Title` not null/whitespace and ≤ 200; `Description` not null/whitespace and ≤ 2000. Failure → `Results.Problem(statusCode: 400, title: "Invalid request")` with a fixed generic message and no echo. Wrong types or malformed JSON are rejected by the framework binder with 400; with ProblemDetails enabled and no developer page the body must be generic — verified by a test. Limits are constants.
   *Alternatives:* DataAnnotations / minimal-API validation (`AddValidation`) — would work, but its default messages name fields and may echo values; FluentValidation — new package, not needed.

6. **Errors.** `AddProblemDetails()`, `UseExceptionHandler()` and `UseStatusCodePages()` in every environment; remove `UseDeveloperExceptionPage`. Place `UseExceptionHandler` first in the pipeline. Unhandled → generic 500 ProblemDetails. Status-code pages give 401/404 a ProblemDetails body.

7. **Secret.** Delete `Notifications:ApiKey` from `appsettings.json`. Add `<UserSecretsId>` to `SupportTickets.csproj` so `dotnet user-secrets` works locally; deployed config comes from `Notifications__ApiKey` or Key Vault (no code change, default configuration providers). `SupportNotifier` keeps reading `config["Notifications:ApiKey"]`, tolerating absence, and logs only the ticket id and a configured/not-configured flag. The SQLite connection string has no credentials and stays in code/config.

8. **Logging.** No logging of bodies, titles, descriptions or the key. No request-logging middleware is added. The existing `Microsoft.AspNetCore` Warning level is kept.

9. **Tests (xunit + WebApplicationFactory, existing serial setup).** Extend `TicketApiTests.cs` or add `TicketSecurityTests.cs` in the same project; `EndpointAuthorizationTests.cs` is not edited. Seed data gives alice tickets 1–3 and bob 4–5 (ids assume the database is empty at first run, so tests should find ids via the list endpoint rather than hard-code them where practical). To test the 500 path and log content, derive a factory that adds a throwing test-only endpoint / a capturing `ILoggerProvider` through `WithWebHostBuilder`. Secrets test reads `appsettings*.json` from the source tree and asserts no `ApiKey` value, and asserts the original key string is absent from `src/`.

## Risks / Trade-offs

- [Tests use one shared `tickets.db` and seed data] → keep serial execution; create new tickets rather than mutating seeded ones; avoid hard-coded ids.
- [Framework binder's 400 body for malformed JSON could include detail] → covered by an explicit test that no submitted text appears in the body; adjust with a custom handling if it does.
- [Bounds (200 / 2000 / 100) are assumptions] → single constants, easy to change; confirmed at review.
- [Removing the key from the file does not make the leaked key safe] → rotate the key and consider history rewrite (operational, outside this change).
- [Behavior change for clients that sent no header or set owner/status] → intended; documented in proposal Impact.
- [Deployments without `Notifications__ApiKey`] → app still starts, stub logs "not configured"; the real notifier (future) must fail loudly.
