# Tasks

## 1. Project setup

- [x] 1.1 Create a .NET 10 minimal API project with a single `Program.cs` and verify `dotnet build` succeeds
- [x] 1.2 Add the EF Core SQLite package (`Microsoft.EntityFrameworkCore.Sqlite`) and verify `dotnet build` still succeeds

## 2. Ticket model and storage

- [x] 2.1 Add a single `Ticket` class (Id, Title, Description, Status enum `Open | InProgress | Closed`, OwnerId, CreatedAt) in `Program.cs`, used for persistence and for request/response bodies, and verify it builds
- [x] 2.2 Add an EF Core `DbContext` using the SQLite file `tickets.db`, create the schema at startup, and verify `tickets.db` is created when the app runs
- [x] 2.3 Seed the database at startup if empty (`alice` 3 tickets, `bob` 2 tickets) and verify `GET /tickets` returns 3 tickets for `X-User-Id: alice` and 2 for `bob`, and that restarting does not add more

## 3. Endpoints

- [x] 3.1 Implement `POST /tickets`: bind the body to `Ticket`, fill in OwnerId from `X-User-Id` and CreatedAt if not sent, and verify the response contains the id, status `Open`, owner and creation time
- [x] 3.2 Implement `GET /tickets/{id}` and verify it returns the ticket created in 3.1, and 404 for an id that does not exist
- [x] 3.3 Implement `GET /tickets`: return the tickets owned by the `X-User-Id` caller, newest first, and verify the order after creating a new ticket
- [x] 3.4 Turn on the developer exception page so errors show full details

## 4. Notification

- [x] 4.1 Add a `SupportNotifier` stub that reads `Notifications:ApiKey` from configuration and logs a notification for each new ticket; add the key to `appsettings.json`

## 5. Tests and container

- [x] 5.1 Add `tests/SupportTickets.Tests` (xunit, `WebApplicationFactory`) with tests for create, view by id and list newest first, and verify `dotnet test` passes
- [x] 5.2 Add a Dockerfile (build on `sdk:10.0`, run on `aspnet:10.0.0`, port 8080) and verify `docker build` succeeds
