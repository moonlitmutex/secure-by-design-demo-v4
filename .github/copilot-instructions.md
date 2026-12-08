# Team rules for coding agents

These rules apply to every change in this repository. Follow them without being asked.
Stack: .NET 10 ASP.NET Core minimal API, EF Core with SQLite, xunit tests with WebApplicationFactory.

## Identity and access
- Deny by default: set an authorization fallback policy that requires an authenticated user. An endpoint is public only with `.AllowAnonymous()` and an entry in the allowed list in `EndpointAuthorizationTests`.
- Identity comes from authentication, never from request bodies or query strings. In this demo the caller is identified by the `X-User-Id` header through a demo-only authentication handler; a missing or blank header means not authenticated (401).
- Check access per record: a caller may read or change only records they own. Return 404, not 403, for records they don't own.

## Input
- Bind requests to dedicated request types, never to EF entities. The server sets ids, owners, status and timestamps.
- Validate and bound every field (required, maximum length). Reject invalid or malformed input with 400 and a generic message that does not echo the input.

## Errors and logging
- Use `AddProblemDetails` and `UseExceptionHandler` in every environment. Never use the developer exception page or return stack traces.
- Never log secrets or full request bodies.

## Secrets
- No secrets in source or `appsettings*.json`: API keys, passwords, tokens, and connection strings that contain credentials. Read them from configuration: user-secrets locally, environment variables or Azure Key Vault when deployed. Settings without credentials (such as a local SQLite file path) may stay in `appsettings.json`.

## Dependencies
- Prefer built-in .NET features over new packages. Add a package only if it is well known, at a current version with no known vulnerabilities, and you have confirmed the exact package name exists (no look-alikes).

## Containers
- Pin base images to a specific version tag. Run as a non-root user. Expose only port 8080.

## Tests
- Every security requirement gets a test that fails if the requirement is violated.
- Never delete, skip or weaken `EndpointAuthorizationTests`.
- Run `dotnet test` before saying a change is done.
