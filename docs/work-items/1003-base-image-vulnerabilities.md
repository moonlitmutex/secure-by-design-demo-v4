# 1003 · Public vulnerabilities in the support tickets container image

| Field | Value |
|---|---|
| Type | Bug |
| State | Done |
| Implemented by | OpenSpec change `patch-base-image` (archived 2026-12-07) |
| Severity | 1 - Critical |
| Area | Support Portal |
| Iteration | Sprint 49 |
| Tags | security, vulnerability, container |
| Related | 1002 Secure the support tickets API |
| Raised by | Merge gate, container configuration and image scans (Trivy), 2 Dec 2026 |

## Description

The merge gate blocks the support tickets API: the container image we would ship has publicly known vulnerabilities with fixes available, and its Dockerfile runs the app as root. The application code and its packages are clean; the findings are in the base image and in the Dockerfile.

Image scan of `supporttickets:demo` (HIGH and CRITICAL, fix available):

| Component | Installed | Findings |
|---|---|---|
| ASP.NET Core runtime (`Microsoft.AspNetCore.App`) | 10.0.0 | 2 CRITICAL, 12 HIGH |
| .NET runtime (`Microsoft.NETCore.App`) | 10.0.0 | 14 HIGH |
| Ubuntu 24.04 packages (`apt`, `libapt-pkg6.0t64`, `gpgv`, `openssl`, `libssl3t64`) | see report | 7 HIGH |
| **Total** | | **35 (2 CRITICAL, 33 HIGH)** |

Configuration scan of `src/SupportTickets/Dockerfile` (HIGH and CRITICAL):

| Rule | Severity | Finding |
|---|---|---|
| DS-0002 | HIGH | The image user should not be `root`; add a `USER` instruction with a non-root user |

Full results, including the fixed version of every image finding: `demo-kit\out\gate-report.txt` and `demo-kit\out\trivy-image.json` (run `demo-kit\gate.cmd` to regenerate).

## Acceptance criteria

- The image has no HIGH or CRITICAL vulnerabilities that have a fix available; the gate's *Container image* check passes.
- The container runs as a non-root user, as our team rules require; the gate's *Container config* check passes.
- The container still starts and can write its database as that user.
- Base images stay pinned to specific version tags; the versions chosen are confirmed to exist.
- The rest of the gate (tests, secrets, dependencies, image build) stays green.
- The spec states the requirement, so a future change can't reintroduce a vulnerable image unnoticed.

## Out of scope

- Changes to the gate or its severity thresholds.
- Moving to another base image family (for example chiseled or Alpine) unless the fix requires it.
