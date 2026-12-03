# Agent log

Mistakes made by AI coding agents that were caught, how they were caught, and the guard added so they cannot come back. Format is described in `CLAUDE.md`.

<!-- Newest entry first. -->

## 2026-12-03 Flaky Compose smoke test: startup race
- What happened: the `images` job added in PR [#11](https://github.com/hugohu789-droid/fleetcheck/pull/11) (commit [328035a](https://github.com/hugohu789-droid/fleetcheck/commit/328035af5bb44964a029861dcb87d6a1aafbb653)) started the stack with `docker compose up --wait`, but only `postgres` had a healthcheck. For `api` and `web`, `--wait` returned as soon as the containers started, and the smoke test's first `curl` could reach Nginx while it was still writing its config from the template. Its `--retry-connrefused` does not retry a reset connection. The PR runs passed by luck.
- How it was caught: CI, the first run of the main pipeline after PR [#13](https://github.com/hugohu789-droid/fleetcheck/pull/13) ([run](https://github.com/hugohu789-droid/fleetcheck/actions/runs/47051757659)): `checks / images`, step "Smoke test through Nginx", `curl: (56) Recv failure: Connection reset by peer`, 0.5 s after `--wait` reported the stack healthy.
- Fix: commit [8a74107](https://github.com/hugohu789-droid/fleetcheck/commit/8a74107100d35af126c0e7e43d11938fd2e2f525): a healthcheck on `web` that calls `/api/health` through Nginx (so it also covers the API, whose chiseled image cannot be probed from inside), and `--retry-all-errors` on the first `curl`. No sleep added.
- Guard added: `docker compose up --wait` now waits for a request through the whole stack to work. Checked by cold-starting the stack five times with a first `curl` that has no retries (all answered), and by pointing Nginx at a dead API port (`--wait` fails). Proposed line for `CLAUDE.md`, under "How to work on a task": "A test that waits for a service waits for a readiness check (a healthcheck, `--wait`, a retry on every error), never for a fixed sleep or for the container merely having started."

## 2026-12-03 Private constants named without the underscore prefix, again
- What happened: in the I0 deployment task (branch `i0/deploy`), new private `const` fields in `HealthEndpointTests` and `PostgresConnectionStringTests` were named in PascalCase. The `.editorconfig` naming rule for private fields covers constants too, so they need `_camelCase`. Same rule as the entry below.
- How it was caught: the local `dotnet format backend/FleetCheck.sln --verify-no-changes` run before the first push (IDE1006). It never reached CI.
- Fix: renamed to `_leakHost`, `_leakDatabase`, `_leakUser`, `_leakPassword` and `_neonUrl` before the first commit of the branch.
- Guard added: none new. The guard from the entry below (lint before every push) caught it as intended.

## 2026-12-03 Architecture tests pushed without running the linter
- What happened: the architecture tests in PR [#2](https://github.com/hugohu789-droid/fleetcheck/pull/2) (commit [ed72161](https://github.com/hugohu789-droid/fleetcheck/commit/ed72161f20de4575707227d73f232fdb5af88afe)) were written before CI existed and were only built and tested locally, never linted. The private static readonly fields `Banned` (in `QueryFilterTests` and `DomainClockTests`) and `CallOpCodes` (in `BannedCallRule`) broke the `_camelCase` rule for private fields in `.editorconfig` (IDE1006). `dotnet build` does not report IDE style rules, so the build stayed green.
- How it was caught: CI, the Lint step (`dotnet format --verify-no-changes`) of the PR pipeline, on its first run for PR #2 ([run](https://github.com/hugohu789-droid/fleetcheck/actions/runs/47036835137)).
- Fix: renamed the fields to `_bannedMethods` and `_callOpCodes` in commit [99faab9](https://github.com/hugohu789-droid/fleetcheck/commit/99faab9f0308961d0bf0729b8989a730df8eb70c); `.editorconfig` unchanged.
- Guard added: `dotnet format backend/FleetCheck.sln --verify-no-changes` in the Commands section and in step 4 of "How to work on a task" in `CLAUDE.md`, so it is run locally before every push (PR [#3](https://github.com/hugohu789-droid/fleetcheck/pull/3)); and `backend` is a required status check on `main`, so a PR that fails lint cannot be merged.
