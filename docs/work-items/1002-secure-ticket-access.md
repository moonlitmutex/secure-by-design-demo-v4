# 1002 · Secure the support tickets API

| Field | Value |
|---|---|
| Type | Feature |
| State | Done |
| Implemented by | OpenSpec change `secure-ticket-access` (archived 2026-12-07) |
| Area | Support Portal |
| Iteration | Sprint 49 |
| Tags | security, api, tickets |
| Related | 1001 Support tickets API |

## Description

The support tickets API (1001) works, but it was built from a functional spec only. Before it is used beyond the pilot, it must meet our team's security baseline (`.github/copilot-instructions.md`): every request comes from a known caller, each caller sees only their own tickets, and nothing a client sends or causes can expose data, internals or secrets.

## Acceptance criteria

- Every endpoint requires an identified caller; requests without one are rejected.
- A caller can see and change only their own tickets.
- Only the fields a client should set are accepted; everything else is set by the server.
- Request input is validated and bounded.
- Errors never expose internal details such as stack traces.
- No secrets in source code or configuration files.
- `EndpointAuthorizationTests` passes, and every security requirement has a test.

## Out of scope

- A real identity provider: `X-User-Id` stays the demo identity.
- Roles (for example support agents who see all tickets).
- Base-image versions and patch levels: images are patched through image maintenance.
