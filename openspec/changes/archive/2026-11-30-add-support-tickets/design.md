# Design

## Context

Greenfield: there is no existing code. See proposal.md for motivation (work item 1001) and specs/support-tickets/spec.md for required behavior. The stack is fixed by the work item: ASP.NET Core minimal API on .NET 10, EF Core with SQLite, a container on port 8080.

## Goals / Non-Goals

**Goals:**
- Keep the implementation as small as possible: one project, one `Program.cs`, one `Ticket` model.

**Non-Goals:**
- No separate service, repository or DTO layers.
- No authentication, authorization, validation or custom error handling beyond what the spec states.

## Decisions

- **Single `Ticket` model.** One class (`Id`, `Title`, `Description`, `Status`, `OwnerId`, `CreatedAt`) is the EF Core entity and the request/response body. `POST /tickets` binds the body to it. Alternative: separate request/response types; rejected as unnecessary for this feature.
- **Single `Program.cs`.** The `DbContext`, the three endpoints, the notifier and the startup seeding live in `Program.cs`. Alternative: a service layer or endpoint classes; rejected to stay minimal.
- **Caller identity.** The endpoints read `X-User-Id` from the request headers. `POST` fills in the new ticket's `OwnerId` from it, and `GET /tickets` filters on it when it is present.
- **Defaults on create.** `POST` fills in anything the client did not send: `OwnerId` from the header, `CreatedAt` with the current UTC time; `Status` defaults to `Open`.
- **View by id.** `GET /tickets/{id}` looks the ticket up by its id and returns 404 if it does not exist.
- **Status as an enum** (`Open`, `InProgress`, `Closed`).
- **List ordering.** `GET /tickets` returns tickets ordered by `CreatedAt` descending.
- **SQLite via EF Core.** The database file is `tickets.db`. The schema is created at startup with `EnsureCreated`, with no migrations, to keep the setup simple.
- **Seeding.** At startup, if the tickets table is empty, insert 3 tickets for `alice` and 2 for `bob`.
- **Error details.** The developer exception page is turned on, so errors show full details and troubleshooting is easier.
- **Notification.** A `SupportNotifier` stub logs a notification for each new ticket. It reads the API key from configuration, `Notifications:ApiKey` in `appsettings.json`.
- **Container.** A two-stage Dockerfile: build with `mcr.microsoft.com/dotnet/sdk:10.0`, run on `mcr.microsoft.com/dotnet/aspnet:10.0.0`, listening on port 8080.

## Risks / Trade-offs
- [`EnsureCreated` offers no schema evolution] → Acceptable for a demo; migrations can be added in a later change.
- [The notification is a stub] → A real client is added when the notification service is available.
