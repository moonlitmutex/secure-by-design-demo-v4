# container-image Specification

## Purpose

Defines what the shipped support tickets container image must satisfy: patched and pinned base images, no fixable serious vulnerabilities, a non-root runtime, and a working database. It keeps a vulnerable or root image from coming back unnoticed.

## Requirements

### Requirement: Base images are pinned to specific versions
Every `FROM` instruction in the Dockerfile SHALL name a base image with a specific version tag. A missing tag, `latest`, or a floating tag that names only a major or major.minor version (for example `10.0`) SHALL NOT be used. Each tag SHALL exist in its registry.

#### Scenario: Floating tag rejected (abuse case)
- **WHEN** a `FROM` instruction has no tag, the tag `latest`, or a tag with fewer than three version parts such as `10.0`
- **THEN** the Dockerfile test fails

#### Scenario: Pinned tags accepted
- **WHEN** every `FROM` instruction names a tag with a full version, such as `10.0.15-noble`
- **THEN** the Dockerfile test passes

#### Scenario: Tag existence confirmed
- **WHEN** a base image tag is chosen or changed
- **THEN** the tag is confirmed to exist in the registry before it is used, and the image build succeeds with it

### Requirement: Runtime base image includes the security patches
The runtime base image of the final stage SHALL be at ASP.NET Core runtime version 10.0.15 or later on the 10.0 line, the lowest version that fixes every HIGH and CRITICAL runtime vulnerability found in work item 1003. It SHALL stay on the Ubuntu 24.04 family.

#### Scenario: Old runtime rejected (abuse case)
- **WHEN** the final stage is based on an aspnet image older than 10.0.15, such as `10.0.0`
- **THEN** the Dockerfile test fails

#### Scenario: Patched runtime accepted
- **WHEN** the final stage is based on `aspnet:10.0.15-noble` or a later 10.0 patch version
- **THEN** the Dockerfile test passes

### Requirement: Image has no fixable HIGH or CRITICAL vulnerabilities
The built image SHALL contain no HIGH or CRITICAL vulnerability that has a fix available, in the .NET runtimes, the operating system packages or the application packages.

#### Scenario: Image scan is clean
- **WHEN** the gate builds `supporttickets:demo` and scans it for HIGH and CRITICAL vulnerabilities with fixes available
- **THEN** the Container image check passes with no findings

#### Scenario: Fixable vulnerability blocks the change (abuse case)
- **WHEN** the image contains a HIGH or CRITICAL vulnerability with a fixed version available
- **THEN** the Container image check fails and the gate is red

### Requirement: Container runs as a non-root user
The container SHALL run the application as a non-root user. The Dockerfile's final stage SHALL end with a `USER` instruction that names a non-root user, and the user SHALL NOT be `root` or uid 0.

#### Scenario: Root user rejected (abuse case)
- **WHEN** the final stage has no `USER` instruction, or its last `USER` instruction is `root` or `0`
- **THEN** the Dockerfile test fails and the gate's Container config check fails

#### Scenario: Application process is not root
- **WHEN** the container is started from the built image
- **THEN** the application process runs as a user with a non-zero uid

### Requirement: Container still serves requests and stores tickets as non-root
The container SHALL start as the non-root user and SHALL be able to create and write its SQLite database `tickets.db`. It SHALL expose only port 8080.

#### Scenario: Container starts and stores a ticket
- **WHEN** the container is started and user `alice` creates a ticket with `POST /tickets`, then lists tickets with `GET /tickets`
- **THEN** the create returns 201, the list contains the ticket, and the logs show no database permission error

#### Scenario: Only port 8080 exposed
- **WHEN** the Dockerfile is inspected
- **THEN** its only `EXPOSE` instruction is for port 8080

#### Scenario: Application files cannot be modified by the runtime user (abuse case)
- **WHEN** the container's non-root user tries to overwrite a published application file such as `SupportTickets.dll`
- **THEN** the write is denied
