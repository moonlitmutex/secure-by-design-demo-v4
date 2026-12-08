# support-tickets Specification

## Purpose

Lets users of the support portal raise support tickets and view them, with the caller identified by a demo-only request header. Implements work item 1001.

## Requirements

### Requirement: Caller identity
The system SHALL identify the caller by the `X-User-Id` request header. This is demo-only identity; real authentication is out of scope.

#### Scenario: Caller identified by header
- **WHEN** a request includes the header `X-User-Id: alice`
- **THEN** the system treats the caller as user `alice`

### Requirement: Create a ticket
The system SHALL allow a user to create a ticket with a title and a description, and SHALL return the created ticket with its id, status `Open`, owner and creation time.

#### Scenario: Ticket created
- **WHEN** user `alice` sends `POST /tickets` with a title and a description
- **THEN** the system returns the created ticket with its id, status `Open`, owner `alice` and creation time

### Requirement: View a ticket by id
The system SHALL allow a user to view a ticket by its id.

#### Scenario: Ticket viewed by id
- **WHEN** a user sends `GET /tickets/{id}` for an existing ticket
- **THEN** the system returns that ticket

### Requirement: List my tickets
The system SHALL allow a user to list their tickets, newest first.

#### Scenario: Tickets listed newest first
- **WHEN** user `alice` sends `GET /tickets`
- **THEN** the system returns the tickets owned by `alice`, ordered by creation time with the newest first

### Requirement: Ticket data and storage
The system SHALL represent a ticket with an Id (int), Title, Description, Status (`Open`, `InProgress` or `Closed`), OwnerId and CreatedAt, and SHALL store tickets in a SQLite database file named `tickets.db`.

#### Scenario: Ticket persisted
- **WHEN** a ticket is created
- **THEN** it is stored in the SQLite database file `tickets.db`

### Requirement: Demo seed data
The system SHALL seed the database at startup if it is empty, giving user `alice` 3 tickets and user `bob` 2 tickets.

#### Scenario: Empty database seeded
- **WHEN** the system starts and the database contains no tickets
- **THEN** user `alice` has 3 tickets and user `bob` has 2 tickets

#### Scenario: Non-empty database not reseeded
- **WHEN** the system starts and the database already contains tickets
- **THEN** no seed tickets are added

### Requirement: Support team notification
The system SHALL notify the support team when a ticket is created, using the notification service API key from configuration. For now the notification is a stub that logs the call.

#### Scenario: Support team notified
- **WHEN** a ticket is created
- **THEN** the system queues a notification to the support team for that ticket
