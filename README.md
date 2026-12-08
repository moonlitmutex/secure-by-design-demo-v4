# Secure by design: demo repo

Companion repo for the talk **"From Prompt to Production: Security by Design for Agentic Development"** (DevCon Pune, 12 Dec 2026). Use it to run the demo yourself.

We work from work items (Azure DevOps in real life, Markdown files in `docs/work-items/` here). Each work item becomes one [OpenSpec](https://github.com/Fission-AI/OpenSpec) change: proposal, design, spec and tasks. The coding agent then implements the change, and it is archived into the living spec. A local gate checks every result the way a merge gate would.

1. **WI 1001, support tickets API.** Built from a plain, functional spec. It works and its tests pass, but six simple attacks get in and the gate is red.
2. **WI 1002, secure the support tickets API.** Team secure defaults, plus a proposal that has to answer six security questions. After the agent implements it, the attacks fail, but the gate is still red on the container: it runs as root and its runtime has public CVEs. The gate's findings become **WI 1003**.
3. **WI 1003, base image vulnerabilities.** The agent reads the scan report, works out the fixed versions, pins a patched image, runs it as a non-root user, and the gate goes green.

> **Deliberately vulnerable.** The code on `main` is insecure on purpose. It is the "before" picture: open endpoints, a hardcoded API key and an outdated base image. Don't copy it into real projects. The API key in `appsettings.json` is a **made-up demo value**, not a real credential.

## Branches

| Branch | State |
|---|---|
| `main` | **Start here.** WI 1001 done (a working but insecure API); WI 1002 is new. Team defaults are in place: `.github/copilot-instructions.md`, the proposal rules in `openspec/config.yaml` and a failing endpoint authorization test. |
| `api-secured` | The final secured service. Two commits on top of `main`: **WI 1002** (change `secure-ticket-access`, attacks blocked; the gate is red on the container and raises WI 1003) and **WI 1003** (change `patch-base-image`, gate green). |

```
git clone https://github.com/moonlitmutex/secure-by-design-demo-v4.git
cd secure-by-design-demo-v4
```

- To run the prompts yourself, start from `main` on a branch of your own: `git switch -c my-run main`.
- To see the result, check out `api-secured`. To compare: `git diff main api-secured`.
- To start Part 2 from the state after WI 1002: `git switch -c my-part2 api-secured~1`.

The app is a .NET 10 ASP.NET Core minimal API, with EF Core and a seeded SQLite database: alice owns tickets 1 to 3, bob owns tickets 4 and 5. The endpoints are `POST /tickets`, `GET /tickets/{id}` and `GET /tickets`. The caller is identified by a demo-only `X-User-Id` header.

## What you need

- .NET 10 SDK, Docker Desktop (running), Node 20.19 or later, Git, and VS Code with GitHub Copilot in **Agent** mode. The demo used the model **Claude Sonnet 5.5 (High)**.
- The OpenSpec CLI: `npm install -g @fission-ai/openspec@latest`. The OpenSpec skills (`/openspec-propose`, `/openspec-apply-change`, `/openspec-archive-change`) are already in the repo under `.agents/`.
- Windows: the scripts in `demo-kit\` are PowerShell and `.cmd`, and use `curl.exe`, which is built into Windows 10 and later.

### Tools to copy into the repo

Trivy and Gitleaks are not committed (`tools\` is git-ignored). Download the Windows x64 releases and unzip them to:

| Tool | Put it at | Download |
|---|---|---|
| Trivy (0.76.2 used in the demo) | `tools\trivy\trivy.exe` | https://github.com/aquasecurity/trivy/releases |
| Gitleaks (8.25 or later; 8.30.1 used) | `tools\gitleaks\gitleaks.exe` | https://github.com/gitleaks/gitleaks/releases |

If you work in more than one folder (for example a second clone at `api-secured`), copy `tools\` into each one.

## The two scripts

**`demo-kit\probes.cmd`** sends six requests an attacker would try to the running app (default `http://localhost:5275`) and prints PASS or FAIL for each:

| Probe | Secure answer |
|---|---|
| bob reads alice's ticket | 404 |
| list tickets with no identity | 401 |
| POST sets owner and status | ignored (or 400) |
| POST with an existing id | new ticket or 400, no stack trace |
| malformed JSON | 400, no stack trace |
| 10,000-character title | 400 |

Start the app first (`cd src\SupportTickets` then `dotnet run`), and run the probes from the repo root in a second terminal.

**`demo-kit\gate.cmd`** is the merge gate. It runs build and tests, Gitleaks (secrets in `src`), a NuGet audit, Trivy config (Dockerfile), a Docker build, and a Trivy image scan (HIGH and CRITICAL findings that have a fix). The console prints one line per check, then `GATE: RED` or `GATE: GREEN`. Full output goes to `demo-kit\out\gate-report.txt`, raw results to `demo-kit\out\*.json`, and the image SBOM to `demo-kit\out\sbom.cdx.json`. Use `gate.cmd -SkipImage` to skip the two image steps.

## The prompts

All six prompts are also in `demo-kit\prompts.md` for copy and paste. Run them in Copilot Agent mode. Agent output varies between runs, so treat the expected results as pass criteria, not exact wording.

### Before you start (on `main`)

Read `docs/work-items/1001-support-tickets-api.md` and the functional spec in `openspec/specs/support-tickets/spec.md`. Run the app and `demo-kit\probes.cmd`. Expected: **6 of 6 FAIL**.

### Part 1: WI 1002

Read `docs/work-items/1002-secure-ticket-access.md`, `.github/copilot-instructions.md` and the `rules:` in `openspec/config.yaml`.

**Prompt 1: proposal (new chat)**

```
/openspec-propose secure-ticket-access

Implement work item docs/work-items/1002-secure-ticket-access.md. Follow our team rules in .github/copilot-instructions.md and the proposal rules in openspec/config.yaml. Read the current code first, answer the six security questions from the current behaviour, and turn each answer into requirements with WHEN/THEN scenarios, including abuse cases.
```

**Prompt 2: implement (same chat)**

```
/openspec-apply-change secure-ticket-access

Follow .github/copilot-instructions.md. For each requirement, write the failing test first, then the fix. Work through tasks.md in order and tick off each task. Finish by running dotnet test; every test, including EndpointAuthorizationTests, must pass.
```

**Prompt 3: close the change (same chat)**

```
/openspec-archive-change secure-ticket-access
```

Expected: probes **6 of 6 PASS**. `demo-kit\gate.cmd` is still red on two checks, **Container config** (the image runs as root) and **Container image** (fixable HIGH and CRITICAL CVEs in the base image). Write those findings up as WI 1003, or take `docs/work-items/1003-base-image-vulnerabilities.md` from `api-secured`. The first commit on `api-secured` holds this state.

### Part 2: WI 1003

First run `demo-kit\gate.cmd` once so that `demo-kit\out\` holds the red report. The prompt reads it.

**Prompt 4: proposal (new chat)**

```
/openspec-propose patch-base-image

Implement work item docs/work-items/1003-base-image-vulnerabilities.md. The gate's results are in demo-kit\out\gate-report.txt, with the raw scan in demo-kit\out\trivy-image.json. Work out from the findings which versions fix each one, and plan the change so the image passes the gate. A task must confirm that any version or image tag exists before it is used.
```

**Prompt 5: implement (same chat)**

```
/openspec-apply-change patch-base-image

Follow .github/copilot-instructions.md. Run demo-kit\gate.cmd until it is green, then tell me what you changed and why.
```

**Prompt 6: close the change (same chat)**

```
/openspec-archive-change patch-base-image
```

Expected: a small Dockerfile change (a pinned, patched runtime image, a pinned SDK image and a non-root user), tests that keep it that way, **GATE: GREEN** and a fresh SBOM. The living specs in `openspec/specs/` now cover both the API and the container image. This is the state at the tip of `api-secured`.

If a newer .NET 10 patch ships after the talk, your run may pick a later image tag than `api-secured` does. That's expected: the agent reads the fixed versions from the scan report.

## CI pipeline (GitHub Actions)

`.github/workflows/pipeline.yml` runs the same checks as the local gate. It runs only by hand, because `main` is red on purpose. Go to **Actions > pipeline > Run workflow** and type a branch or commit (for example `api-secured`).

| Job | What it runs | Fails when |
|---|---|---|
| Build and test | `dotnet build`, `dotnet test` | a test fails |
| Image build and Trivy | Docker build, Trivy config on the Dockerfile, Trivy image scan (fixable HIGH/CRITICAL), CycloneDX SBOM | any fixable HIGH or CRITICAL finding |
| Secrets (Gitleaks) | Gitleaks on `src/SupportTickets` | a secret is found |

On `main` the image and secrets jobs are red. On the first commit of `api-secured` (WI 1002; paste its commit id) only the image job is red. On `api-secured` all three are green.

## Not covered

Real authentication, roles, rate limiting, TLS and securing the agent itself. Gitleaks scans only `src`, so the demo key stays in git history after the fix; in a real project you would rotate it.
