# Proposal

## Why

Work item **1001 (Support tickets API)**: users of the support portal need a way to raise support tickets and view them, and the support team needs to hear about new tickets. There is no tickets API yet.

## What Changes

- Add an ASP.NET Core minimal API (.NET 10) with three endpoints: `POST /tickets`, `GET /tickets/{id}`, `GET /tickets`.
- Identify the caller by the `X-User-Id` request header (demo-only identity; real authentication is out of scope).
- Store tickets in a SQLite database file (`tickets.db`) using EF Core.
- Seed the database at startup if empty: user `alice` gets 3 tickets, user `bob` gets 2 tickets.
- Notify the support team of each new ticket through a notification stub that uses the notification service API key.
- Package the API as a container image listening on port 8080.

## Capabilities

### New Capabilities
- `support-tickets`: Creating a ticket, viewing a ticket by id, listing the caller's tickets newest first, and notifying the support team, with the caller identified by the `X-User-Id` header.

### Modified Capabilities

None.

## Impact

- New code: a single .NET 10 minimal API project (`Program.cs`) with one `Ticket` model, a test project, and a Dockerfile.
- New dependencies: EF Core with the SQLite provider.
- New configuration: `Notifications:ApiKey` for the notification service.
- New runtime artifact: `tickets.db` (already git-ignored).
