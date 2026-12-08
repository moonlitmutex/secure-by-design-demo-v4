# support-tickets Specification

## Purpose

Lets users of the support portal raise support tickets and view them, with the caller identified by a demo-only request header. Implements work item 1001.

## Requirements

### Requirement: Caller identity
The system SHALL identify the caller by the `X-User-Id` request header and SHALL require an identified caller on every endpoint. A missing, blank or oversized (more than 100 characters) header means the caller is not identified. This is demo-only identity; real authentication is out of scope.

#### Scenario: Caller identified by header
- **WHEN** a request includes the header `X-User-Id: alice`
- **THEN** the system treats the caller as user `alice`

#### Scenario: Missing identity rejected (abuse case)
- **WHEN** a request to any ticket endpoint has no `X-User-Id` header
- **THEN** the system responds 401 and returns no ticket data

#### Scenario: Blank identity rejected (abuse case)
- **WHEN** a request to any ticket endpoint has an `X-User-Id` header that is empty or only whitespace
- **THEN** the system responds 401 and returns no ticket data

#### Scenario: Oversized identity rejected (abuse case)
- **WHEN** a request has an `X-User-Id` header longer than 100 characters
- **THEN** the system responds 401 and stores nothing

#### Scenario: Identity not taken from the body or query string (abuse case)
- **WHEN** a request has no `X-User-Id` header but carries a user id in the body or query string
- **THEN** the system responds 401

### Requirement: Create a ticket
The system SHALL allow an identified user to create a ticket with a title and a description, and SHALL return the created ticket with its id, status `Open`, owner and creation time.

#### Scenario: Ticket created
- **WHEN** user `alice` sends `POST /tickets` with a title and a description
- **THEN** the system returns 201 with the created ticket with its id, status `Open`, owner `alice` and creation time

### Requirement: View a ticket by id
The system SHALL allow an identified user to view a ticket by its id only if they own it.

#### Scenario: Ticket viewed by id
- **WHEN** user `alice` sends `GET /tickets/{id}` for a ticket owned by `alice`
- **THEN** the system returns that ticket

#### Scenario: Another user's ticket hidden (abuse case)
- **WHEN** user `bob` sends `GET /tickets/{id}` for a ticket owned by `alice`
- **THEN** the system responds 404 with the same response as for a ticket that does not exist, and returns none of the ticket's data

#### Scenario: Unknown ticket
- **WHEN** user `alice` sends `GET /tickets/{id}` for an id that does not exist
- **THEN** the system responds 404

### Requirement: List my tickets
The system SHALL allow an identified user to list their own tickets, newest first, and SHALL never include tickets owned by other users.

#### Scenario: Tickets listed newest first
- **WHEN** user `alice` sends `GET /tickets`
- **THEN** the system returns only the tickets owned by `alice`, ordered by creation time with the newest first

#### Scenario: No identity does not list everything (abuse case)
- **WHEN** a request to `GET /tickets` has a missing or blank `X-User-Id` header
- **THEN** the system responds 401 and returns no tickets

#### Scenario: Filter by query string cannot reach other users' tickets (abuse case)
- **WHEN** user `bob` sends `GET /tickets?ownerId=alice`
- **THEN** the system returns only tickets owned by `bob`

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
The system SHALL notify the support team when a ticket is created, using the notification service API key read from configuration that is not stored in source or settings files. For now the notification is a stub that logs the call without the key and without ticket content.

#### Scenario: Support team notified
- **WHEN** a ticket is created
- **THEN** the system queues a notification to the support team for that ticket

#### Scenario: Notification logged without secrets or content
- **WHEN** a ticket is created and the notification is queued
- **THEN** the log entry contains the ticket id and whether a key is configured, but neither the key, the title nor the description

### Requirement: Every endpoint requires authentication by default
The system SHALL deny by default: every endpoint SHALL require an identified caller unless it is explicitly marked public and listed in the allowed-anonymous list of the endpoint authorization test. The ticket endpoints SHALL NOT be public.

#### Scenario: New endpoint without a rule is not public
- **WHEN** an endpoint is added with no explicit authorization rule
- **THEN** requests without an identified caller are rejected with 401

#### Scenario: Anonymous endpoint must be listed
- **WHEN** an endpoint is marked as allowing anonymous access but is not on the allowed list in the endpoint authorization test
- **THEN** the endpoint authorization test fails

### Requirement: Ticket access is limited to the owner
The system SHALL let a caller read or change only tickets they own, and SHALL answer a request for a ticket owned by someone else exactly as it answers a request for a ticket that does not exist.

#### Scenario: Ids cannot be guessed to read other users' tickets (abuse case)
- **WHEN** user `bob` requests each ticket id in turn
- **THEN** only tickets owned by `bob` are returned, and every other id returns the same 404 as an id that does not exist

#### Scenario: Created ticket is private to its creator
- **WHEN** user `alice` creates a ticket and user `bob` then lists tickets and views that ticket id
- **THEN** the ticket is not in `bob`'s list and viewing it returns 404 for `bob`

### Requirement: Server assigns id, owner, status and creation time
The system SHALL accept only `title` and `description` from the client when creating a ticket, and SHALL set the id, owner, status and creation time itself. The owner is always the identified caller and the status is always `Open`.

#### Scenario: Client-supplied owner ignored (abuse case)
- **WHEN** user `alice` sends `POST /tickets` with a valid title and description and `"ownerId": "bob"`
- **THEN** the created ticket is owned by `alice` and does not appear in `bob`'s tickets

#### Scenario: Client-supplied status, id and time ignored (abuse case)
- **WHEN** user `alice` sends `POST /tickets` with a valid title and description and `"status": "Closed"`, `"id": 1` and `"createdAt": "2000-01-01T00:00:00Z"`
- **THEN** the created ticket has status `Open`, a newly assigned id that does not overwrite an existing ticket, and the server's current time as creation time

### Requirement: Ticket input is validated and bounded
The system SHALL require a non-blank `title` of at most 200 characters and a non-blank `description` of at most 2000 characters, and SHALL reject any other request body with 400 without creating a ticket.

#### Scenario: Missing or blank field rejected (abuse case)
- **WHEN** user `alice` sends `POST /tickets` with no title, a blank title, no description or a blank description
- **THEN** the system responds 400 and creates no ticket

#### Scenario: Oversized field rejected (abuse case)
- **WHEN** user `alice` sends `POST /tickets` with a title longer than 200 characters or a description longer than 2000 characters
- **THEN** the system responds 400 and creates no ticket

#### Scenario: Maximum length accepted
- **WHEN** user `alice` sends `POST /tickets` with a 200-character title and a 2000-character description
- **THEN** the system creates the ticket

#### Scenario: Malformed body rejected (abuse case)
- **WHEN** user `alice` sends `POST /tickets` with malformed JSON, an empty body, a non-JSON content type, or a field of the wrong type such as `"title": 5`
- **THEN** the system responds 400 and creates no ticket

#### Scenario: Non-numeric ticket id rejected (abuse case)
- **WHEN** user `alice` sends `GET /tickets/abc`
- **THEN** the system responds 404 and returns no ticket data

### Requirement: Errors reveal no internal details
The system SHALL return generic problem responses for every error in every environment. Error responses SHALL NOT contain stack traces, exception messages, file paths, SQL, configuration values or any part of the submitted input.

#### Scenario: Unhandled failure returns a generic error (abuse case)
- **WHEN** an unexpected exception occurs while handling a request
- **THEN** the system responds 500 with a generic problem body that contains no stack trace, exception message or file path

#### Scenario: Validation error does not echo input (abuse case)
- **WHEN** a request is rejected with 400 because of its body
- **THEN** the response body does not contain any text that the client submitted

#### Scenario: Error format is the same in every environment
- **WHEN** an error occurs when the application runs in the Development environment
- **THEN** the response is still a generic problem body without a stack trace

### Requirement: Secrets are not stored in source or settings files
The system SHALL read secrets, including the notification service API key, from configuration supplied at run time (user-secrets locally; environment variables or Azure Key Vault when deployed). Source files and `appsettings*.json` SHALL NOT contain API keys, passwords, tokens or connection strings with credentials.

#### Scenario: Settings files hold no secret
- **WHEN** the committed `appsettings*.json` files are inspected
- **THEN** they contain no `Notifications:ApiKey` value or other credential

#### Scenario: Key supplied through configuration
- **WHEN** `Notifications:ApiKey` is supplied through the environment or user-secrets
- **THEN** the notification stub reports that a key is configured, without logging its value

#### Scenario: Key missing
- **WHEN** no `Notifications:ApiKey` is configured
- **THEN** the application still starts and the notification stub reports that no key is configured

### Requirement: Logs contain no secrets or request bodies
The system SHALL NOT write secrets, request bodies, ticket titles or ticket descriptions to logs.

#### Scenario: Create request is logged without content (abuse case)
- **WHEN** user `alice` creates a ticket whose description contains a distinctive text
- **THEN** no log entry contains that text or the notification API key
