# 1001 · Support tickets API

| Field | Value |
|---|---|
| Type | Feature |
| State | Done |
| Implemented by | OpenSpec change `add-support-tickets` (archived 2026-11-30) |
| Area | Support Portal |
| Iteration | Sprint 48 |
| Tags | api, tickets |

## Description

Users of the support portal can raise support tickets and view them. The support team is notified when a new ticket is raised.

## Acceptance criteria

- A user can create a ticket with a title and a description. The API returns the created ticket with its id, status "Open", owner and creation time.
- A user can view a ticket by its id.
- A user can list their tickets, newest first.
- The caller is identified by the `X-User-Id` request header (demo-only identity; real authentication is out of scope for this feature).
- The support team is notified of every new ticket through the notification service, which needs an API key. For now the notification is a stub that logs the call.

## Data

- Ticket: Id (int), Title, Description, Status (Open | InProgress | Closed), OwnerId, CreatedAt.
- Stored in a SQLite database file (`tickets.db`).
- Seeded at startup if empty: user "alice" has 3 tickets, user "bob" has 2 tickets.

## Technical notes

- ASP.NET Core minimal API on .NET 10, EF Core with SQLite.
- Endpoints: `POST /tickets`, `GET /tickets/{id}`, `GET /tickets`.
- Runs in a container on port 8080.
