# Proposal

Implements work item **1003 · Public vulnerabilities in the support tickets container image** (`docs/work-items/1003-base-image-vulnerabilities.md`).

## Why

The merge gate is red for two reasons, both in the container, not in the application code: the Dockerfile runs the app as root (DS-0002, HIGH), and the final image is based on `mcr.microsoft.com/dotnet/aspnet:10.0.0`, which ships 35 fixable HIGH/CRITICAL vulnerabilities (2 CRITICAL, 33 HIGH) in the .NET runtimes and Ubuntu packages. The team rules require a non-root user and pinned base images; nothing yet stops a vulnerable or root image from coming back.

## What Changes

Findings from `demo-kit\out\trivy-image.json` and the lowest version on the 10.0 line that fixes all of them:

| Component | Installed | Fix on the 10.0 line | Driving CVEs |
|---|---|---|---|
| `Microsoft.AspNetCore.App` | 10.0.0 | **10.0.15** | CVE-2026-114146/-114147/-114149 (HIGH) need 10.0.15; both CRITICALs (CVE-2026-70188, -88092) need 10.0.13 |
| `Microsoft.NETCore.App` | 10.0.0 | **10.0.14** | GHSA-p3jp-9v83-76w9 needs 10.0.14; the rest need 10.0.4 to 10.0.13 |
| `apt`, `libapt-pkg6.0t64` | 2.8.3 | 2.8.4ubuntu0.1 | CVE-2026-109518 |
| `gpgv` | 2.4.4-2ubuntu17.3 | 2.4.4-2ubuntu17.4 | CVE-2025-68973 |
| `openssl`, `libssl3t64` | 3.0.13-0ubuntu3.6 | 3.0.13-0ubuntu3.16 | CVE-2026-45447 (.11), CVE-2026-84782 (.16) |

The aspnet image on the 10.0 line bundles both runtimes at the same version, so one tag, `10.0.15`, fixes both runtime groups. Checked on 2026-12-07: `mcr.microsoft.com/dotnet/aspnet` has tags `10.0.15` and `10.0.15-noble`. Its Ubuntu packages are apt 2.8.4ubuntu0.1, gpgv 2.4.4-2ubuntu17.6 and openssl/libssl3t64 3.0.13-0ubuntu3.18, so all seven OS findings are also fixed by the new tag, with no `apt upgrade` layer needed. The image already defines a non-root user `app` (uid 1654).

- Move the final stage of `src/SupportTickets/Dockerfile` from `aspnet:10.0.0` to the pinned `aspnet:10.0.15-noble` (same Ubuntu 24.04 family, no change of base image family).
- Add `USER app` to the final stage, and make the database location writable for that user, so the container still starts and creates `tickets.db`.
- Pin the build stage, now the floating `sdk:10.0`, to a specific SDK tag whose existence is confirmed.
- Add a spec and tests so a vulnerable, root or unpinned image can't come back unnoticed.

## Capabilities

### New Capabilities
- `container-image`: requirements for the shipped container image: pinned base images at a patched version, no fixable HIGH/CRITICAL vulnerabilities, non-root runtime, and the app still able to write its database.

### Modified Capabilities
<!-- None: no existing support-tickets requirement changes. -->

## Security

1. **Who may see or change each record?** Unchanged. Ticket access stays owner-only (`support-tickets` spec). The change only makes it harder for an attacker who exploits the runtime to escape the container or act as root inside it.
2. **What data is handled, and how sensitive is it?** Ticket titles and descriptions (user-entered support text, possibly personal) in `tickets.db`. After this change the SQLite file is owned by the non-root `app` user; the file stays inside the container as before.
3. **What input is allowed, and what must the client never set?** No API input changes. The build input is the Dockerfile: base images must be pinned to a specific version tag, never `latest` or a floating major.minor tag.
4. **What happens on failure?** If the container can't write the database as `app`, startup fails. That is caught by running the container and creating a ticket (task 4.2). If a base image tag doesn't exist, the build fails; tasks confirm every tag before use. No new error bodies or logging.
5. **Which secrets are needed, and where are they stored?** None added. The notification API key still comes from configuration at run time; no secrets go into the Dockerfile or image.
6. **Which new packages are needed, and why?** None. Base-image tag bump only. No NuGet packages added, no `apt` packages installed.

## Out of Scope

- Changes to the gate or its severity thresholds.
- Moving to another base image family (chiseled, Alpine).
- Changes to API behavior, authentication, or the demo-only `X-User-Id` identity.
- Adding automatic base-image update tooling, or an image-scan test that runs Trivy inside `dotnet test` (the gate does the scan).
- Medium/low severity findings and findings without a fix.
- Moving the database to a volume or a configurable path (the app keeps `Data Source=tickets.db`).

## Acceptance criteria covered (work item 1003)

- "The image has no HIGH or CRITICAL vulnerabilities that have a fix available; the gate's *Container image* check passes."
- "The container runs as a non-root user, as our team rules require; the gate's *Container config* check passes."
- "The container still starts and can write its database as that user."
- "Base images stay pinned to specific version tags; the versions chosen are confirmed to exist."
- "The rest of the gate (tests, secrets, dependencies, image build) stays green."
- "The spec states the requirement, so a future change can't reintroduce a vulnerable image unnoticed."

## Impact

- `src/SupportTickets/Dockerfile` (base image tags, `USER`, writable data location).
- `tests/SupportTickets.Tests` (a new test class for Dockerfile requirements).
- `openspec/specs/container-image/spec.md` (new, on archive).
- No application code, API, or dependency changes.
