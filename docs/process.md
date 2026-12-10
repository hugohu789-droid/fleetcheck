# How work is done (from 2026-12-10)

`CLAUDE.md` has the short version. This file has the detail, read when a step needs it. It replaces the step-by-step process CLAUDE.md held until 2026-12-10 (per-behaviour PRs, mock first, rules PRs before each task, reviewer on every PR, separate bookkeeping PRs).

## A feature, start to finish

1. **Spec and plan.** Write or update the feature's file in `specs/`: what it does, the API (paths, requests, responses, errors) and acceptance criteria, each one testable. Add a short plan (tables, endpoints, screens, tests, about ten lines) to the PR description or the spec file. Hugo reviews the spec and plan once. After that, implement without further rules PRs; a detail the spec does not settle is decided in the PR and written into the spec file in the same PR, or, if it changes regulation, tenant isolation or permissions, asked first.
2. **One PR, one complete feature.** API, UI and tests together, so the feature works on the live site when it merges. Aim for 300 to 800 changed lines (generated files and migrations' designer files not counted). Do not split one feature into A, B and C PRs. A bug a visitor can hit gets its own small PR.
3. **Tests first**, from the acceptance criteria: domain tests for rules (from the rule text, edge cases included), integration tests for endpoints (a cross-tenant test for every endpoint with tenant data), component tests for forms.
4. **Real API.** No MSW handler and no temporary types for new screens; types come from the OpenAPI document.
5. **Checks.** The hooks in `.claude/settings.json` format and lint each edited file and run the back-end and front-end tests before `gh pr create`. Before every push still run the full chain: `dotnet format backend/FleetCheck.sln --verify-no-changes`, `dotnet test backend/FleetCheck.sln`, and in `frontend` `npm run lint`, `npm run type-check`, `npm run test`.
6. **Bookkeeping in the PR.** Tick the task in `docs/iterations.md`, add a known issue there if one is found, and add an agent-log entry if there was a real mistake. No separate bookkeeping PR.
7. **Review**, only when the PR touches sign-in, permissions, tenant isolation or money (below). Every other PR merges on green CI.
8. **Merge** (`CLAUDE.md`, Merging), then check the deploy (`main.yml`) and `/api/health` on the live site.

## Review

- **When:** a PR that changes sign-in or tokens, permissions or policies, tenant isolation (query filters, `TenantScope`, `PlatformQuery`, `SignInLookup`, loading referenced IDs) or money (subscriptions, payments). Not for other features, UI, docs or data.
- **How:** the `reviewer` subagent (`.claude/agents/reviewer.md`) as a fresh agent, never a fork, after CI is green. Give it the PR number, base and head refs, and the task line. Post its report on the PR as a comment.
- **Rounds:** one by default. If it has a must-fix, fix it and run a second round on the new commits (give it the previous report and the head it reviewed). At most two; if a must-fix remains after round 2, stop and ask Hugo. If you disagree with a must-fix, explain in a PR comment and stop for Hugo.
- **Should-fix findings** do not block the merge. Work beyond the task is removed and a weakened test restored before merging. A bug a visitor can hit is fixed next, in its own small PR; anything else goes on the known-issues list in `docs/iterations.md` in the same PR or the next feature PR.

## Bug triage

A bug, however found, is fixed now only when it is one of these:
- a bug a visitor can hit through the UI with normal use: an error page, a 500, wrong data shown, a control that does nothing;
- a security or tenant isolation hole;
- data loss, or wrong data written;
- an API problem a screen depends on.

Everything else goes on the known-issues list, not fixed: input only a crafted request can send, missing log rows, comment and doc wording, missing edge-case tests. Known issues wait until after Demo v1.

## Break proofs

A break-and-revert proof (break a check to show its test fails, then restore it) is needed only for tenant isolation checks. Commit the fix first, or break in a stash or a temporary branch; never break and revert by editing the working tree back and forth. Never stop a proof run part-way; if one is stopped, check that no proof process is still running and that `git status` is clean.

## Rule changes

Changes to `CLAUDE.md`, `specs/` outside a feature's own spec work, `.claude/` and the rule docs (`docs/backend.md`, `docs/frontend.md`, `docs/database.md`, `docs/design-system.md`, this file) are collected and sent as one PR a week, which Hugo merges. Propose them in the PR description of the feature that found them, and keep a list in `docs/iterations.md` under "Rule changes for this week".

## Other habits that still hold

- When code handles a concurrency conflict in one write path, check every other write path to the same rows for the same conflict.
- A test that waits for a service waits for a readiness check (a healthcheck, `--wait`, a retry on every error), never a fixed sleep.
- A comment or doc that says later code inherits a rule names the code that enforces it, and a test shows it.

## Agent log

When an agent's mistake is found (by a test, by CI, in review), add one entry to `docs/agent-log.md` in the PR that fixes it, newest first:

```
## YYYY-MM-DD Short title
- What happened: the mistake, and the commit or PR where it appeared.
- How it was caught: test, CI step or review.
- Fix: commit or PR.
- Guard added: the test, architecture rule, lint rule or CLAUDE.md line that now prevents it.
```

`docs/agent-log.md` keeps the latest 20 entries; older ones move to `docs/archive/`.
