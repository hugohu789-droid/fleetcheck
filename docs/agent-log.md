# Agent log

Mistakes made by AI coding agents that were caught, how they were caught, and the guard added so they cannot come back. Format is described in `CLAUDE.md`.

<!-- Newest entry first. -->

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
