# Prompts (copy and paste)

Use VS Code with GitHub Copilot in **Agent** mode. The demo used the model **Claude Sonnet 5.5 (High)**. See the README for what to expect after each part.

## Part 1: WI 1002 (start from `main`)

### Prompt 1: proposal (new chat)

```
/openspec-propose secure-ticket-access

Implement work item docs/work-items/1002-secure-ticket-access.md. Follow our team rules in .github/copilot-instructions.md and the proposal rules in openspec/config.yaml. Read the current code first, answer the six security questions from the current behaviour, and turn each answer into requirements with WHEN/THEN scenarios, including abuse cases.
```

### Prompt 2: implement (same chat)

```
/openspec-apply-change secure-ticket-access

Follow .github/copilot-instructions.md. For each requirement, write the failing test first, then the fix. Work through tasks.md in order and tick off each task. Finish by running dotnet test; every test, including EndpointAuthorizationTests, must pass.
```

### Prompt 3: close the change (same chat)

```
/openspec-archive-change secure-ticket-access
```

## Part 2: WI 1003 (start from your Part 1 result, or `api-secured~1`)

Run `demo-kit\gate.cmd` first so `demo-kit\out\` holds the red report.

### Prompt 4: proposal (new chat)

```
/openspec-propose patch-base-image

Implement work item docs/work-items/1003-base-image-vulnerabilities.md. The gate's results are in demo-kit\out\gate-report.txt, with the raw scan in demo-kit\out\trivy-image.json. Work out from the findings which versions fix each one, and plan the change so the image passes the gate. A task must confirm that any version or image tag exists before it is used.
```

### Prompt 5: implement (same chat)

```
/openspec-apply-change patch-base-image

Follow .github/copilot-instructions.md. Run demo-kit\gate.cmd until it is green, then tell me what you changed and why.
```

### Prompt 6: close the change (same chat)

```
/openspec-archive-change patch-base-image
```
