# Tasks

## 1. Confirm versions and write the failing tests

- [x] 1.1 Confirm the tags exist before using them: query `https://mcr.microsoft.com/v2/dotnet/aspnet/tags/list` and verify `10.0.15-noble` is listed; query `https://mcr.microsoft.com/v2/dotnet/sdk/tags/list`, pick the latest `10.0.4xx` SDK tag and verify it is listed. Verify each with `docker manifest inspect <image>:<tag>` (exit code 0).
- [x] 1.2 Confirm the chosen aspnet image fixes every finding: run `docker run --rm --entrypoint dpkg-query mcr.microsoft.com/dotnet/aspnet:10.0.15-noble -W apt libapt-pkg6.0t64 gpgv openssl libssl3t64` and check the versions are at or above apt/libapt-pkg6.0t64 2.8.4ubuntu0.1, gpgv 2.4.4-2ubuntu17.4, openssl/libssl3t64 3.0.13-0ubuntu3.16; check `/usr/share/dotnet/shared/Microsoft.AspNetCore.App` and `Microsoft.NETCore.App` list 10.0.15; check `id app` shows a non-root uid.
- [x] 1.3 Add `DockerfileTests` to `tests/SupportTickets.Tests` covering the requirements "Base images are pinned", "Runtime base image includes the security patches", "Container runs as a non-root user" and "only port 8080 exposed": each `FROM` has a full version tag and is not `latest`; the final aspnet tag is at least 10.0.15 on the 10.0 line; the final stage's last `USER` is not `root` or `0`; the only `EXPOSE` is 8080. Verify `dotnet test --filter DockerfileTests` fails on the current Dockerfile (floating `sdk:10.0`, `aspnet:10.0.0`, no `USER`).

## 2. Patch the Dockerfile

- [x] 2.1 In `src/SupportTickets/Dockerfile`, set the final stage to `aspnet:10.0.15-noble` and the build stage to the confirmed SDK tag from 1.1. Verify `dotnet test --filter DockerfileTests` passes the pinning and version tests.
- [x] 2.2 Run as non-root with a writable data directory: create `/data` owned by `app`, set `WORKDIR /data`, set `ENV ASPNETCORE_CONTENTROOT=/app`, set `ENTRYPOINT ["dotnet", "/app/SupportTickets.dll"]`, and add `USER app` last in the final stage. Verify `dotnet test --filter DockerfileTests` passes in full.
- [x] 2.3 Smoke test the container as the non-root user: build with `docker build -t supporttickets:demo src\SupportTickets`, run it with `-p 8080:8080`, then verify that `docker exec <id> id -u` prints a non-zero uid, `POST /tickets` with `X-User-Id: alice` returns 201, `GET /tickets` lists it, the logs contain no permission error, and overwriting `/app/SupportTickets.dll` as that user is denied. If the content-root approach fails, record the alternative chosen in design.md (Decision 3). Remove the test container afterwards.

## 3. Run the gate and finish

- [x] 3.1 Run `demo-kit\gate.cmd` and verify the *Container config* and *Container image* checks pass, along with tests, secrets, dependencies and image build: `GATE: GREEN`. If a finding remains, read it in `demo-kit\out\gate-report.txt`, confirm any newer version exists before using it, and update the Dockerfile.
- [x] 3.2 Run `dotnet test` and verify all tests pass, including `EndpointAuthorizationTests` (unchanged) and the new `DockerfileTests`.

## Workflow follow-up

- Archive the change after review so `openspec/specs/container-image/spec.md` is created.
- Update work item 1003 with the versions used and the gate result.
