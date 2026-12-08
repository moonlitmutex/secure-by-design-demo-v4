# Design

## Context

`src/SupportTickets/Dockerfile` has two stages: `sdk:10.0` (build, floating tag) and `aspnet:10.0.0` (final, runs as root, `WORKDIR /app`). The app opens SQLite with the relative path `Data Source=tickets.db`, so the database is created in the process working directory, and the working directory is also the content root where `appsettings.json` is read. The `aspnet` image already defines a non-root user `app` (uid 1654). See proposal.md for the scan findings.

Facts checked on 2026-12-07 against `mcr.microsoft.com/dotnet/aspnet` (tag list and a pulled image):
- Tags `10.0.15` and `10.0.15-noble` exist; `10.0.15` is the latest 10.0 patch.
- `10.0.15` contains `Microsoft.AspNetCore.App` and `Microsoft.NETCore.App` 10.0.15, apt 2.8.4ubuntu0.1, gpgv 2.4.4-2ubuntu17.6, openssl and libssl3t64 3.0.13-0ubuntu3.18. Each is at or above the fixed version in the scan.
- The user `app` (uid 1654, gid 1654) exists.

## Goals / Non-Goals

**Goals:**
- Pick the lowest patch version that fixes every finding, with evidence in the plan, and confirm it exists.
- Run as non-root without changing application code.
- Make the requirement testable in `dotnet test` and in the gate.

**Non-Goals:**
- No `apt-get upgrade` layer, no new packages, no change of base image family.
- No new vulnerability scanning inside `dotnet test`; Trivy in the gate remains the scan.

## Decisions

**1. Final stage: `aspnet:10.0.15-noble`.** Every fix in the scan is covered by 10.0.15: the highest runtime requirement on the 10.0 line is 10.0.15 (CVE-2026-114146/-114147/-114149 for ASP.NET Core) and 10.0.14 for the .NET runtime (GHSA-p3jp-9v83-76w9). The OS packages come with the image, which makes an `apt upgrade` layer unnecessary. Fully specified tag with `-noble` keeps Ubuntu 24.04 even if the unsuffixed tag moves to a new distro. Alternatives: `10.0.14` (leaves the ASP.NET Core HIGHs open); floating `10.0` (unpinned, violates team rules); `apt-get upgrade` on 10.0.0 (non-reproducible, still leaves the runtime vulnerable); chiseled/Alpine (out of scope).

**2. Run as `app` by name.** `USER app` in the final stage, after `COPY`, so the instruction is clear to Trivy (DS-0002) and a reader. Alternative: `USER 1654` or the image's `APP_UID` variable; the name is readable, and the test checks the value is not `root` or `0`.

**3. Keep `/app` read-only for the runtime user; put the database in `/data`.** `tickets.db` is created in the working directory, so a root-owned `/app` would fail with a permission error as `app`. Making `/app` writable would let a compromised process replace `SupportTickets.dll`. So: `RUN mkdir /data && chown app:app /data`, `WORKDIR /data`, and `ENV ASPNETCORE_CONTENTROOT=/app` so `appsettings.json` is still found, with `ENTRYPOINT ["dotnet", "/app/SupportTickets.dll"]`. No application code changes. Alternatives: `chown app /app` (simpler, but the app can rewrite its own binaries); change the connection string to an absolute path (a code change outside this work item's scope); a mounted volume (deployment concern, out of scope). If the content-root approach fails the container smoke test (task 2.3), fall back to a code-free alternative and record it here before continuing.

**4. Pin the build stage.** `sdk:10.0` floats, which the team rule forbids. Pin it to a full SDK tag (for example `10.0.404`) after confirming the tag exists and that its SDK publishes for runtime 10.0.x. The tag is chosen at apply time from the registry tag list, since the SDK band isn't tied to the runtime patch number. The build stage isn't in the shipped image, so this does not change the scan.

**5. Tests read the Dockerfile.** A new `DockerfileTests` class in `tests/SupportTickets.Tests` locates `src/SupportTickets/Dockerfile` by walking up from the test base directory, parses the `FROM`, `USER` and `EXPOSE` lines, and asserts: every `FROM` has a full version tag (three numeric parts, not `latest`); the final stage's aspnet version is at least 10.0.15; the last `USER` is not `root`/`0`; the only `EXPOSE` is 8080. These fail when the requirement is violated, run in `dotnet test`, and need no Docker. Vulnerability freedom and runtime behavior (starts, writes DB, non-root uid, `/app` not writable) are checked by the gate and by a one-time container run, because they need an image.

## Risks / Trade-offs

- [New CVEs appear after 10.0.15] → The gate rescans on every change; the minimum-version test only guards against going back below 10.0.15 and is raised when the floor is raised.
- [`WORKDIR /data` plus `ASPNETCORE_CONTENTROOT` changes how the app finds `appsettings.json`] → Smoke test: run the container and confirm the app starts and a ticket can be created and listed.
- [Data written to `/data` is lost when the container is removed] → Same as before (it was `/app/tickets.db`); persistence is a deployment concern and out of scope.
- [Dockerfile parsing in tests is simple] → It covers the lines in this Dockerfile (single `FROM ... AS ...` stages, no multi-line `FROM`), and fails loudly if no `FROM` is found.

## Migration Plan

Rebuild the image with the new Dockerfile and run the gate. Rollback is reverting the Dockerfile; no data or API changes. The existing `tickets.db` in the old image is demo seed data created on first start.
