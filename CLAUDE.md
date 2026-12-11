# CLAUDE.md

Instructions for AI coding agents working on FleetCheck. Read this file, then only the spec file and docs your task touches. If they disagree, stop and ask.

## Goal now: Demo v1 (target 2026-12-17)

An Org Admin signs in on the live site, sees vehicles with their WoF, CoF, RUC and registration status, sees what is due soon on the dashboard and to-dos, and opens a vehicle to see its dates and history. Nothing else until that works on the live site. Tasks: `docs/iterations.md`.

Platform work is frozen until then: no auth, security-log, edge-case or admin features (organisations, subscriptions, payments, renewal tokens, visit statistics). They wait in "After Demo v1" in `docs/iterations.md`.

## Project

Multi-tenant fleet compliance web app: works out which rules (WoF, CoF, Rego, RUC, NSW safety check, licences) apply to each vehicle and warns before anything falls due. Back end: ASP.NET Core (.NET 10), EF Core, PostgreSQL. Front end: Vue 3, TypeScript, Vite, Naive UI. Hosting: Azure Container Apps, Neon PostgreSQL.

## Commands

```bash
docker compose up                      # whole stack (http://localhost:8080)
dotnet test backend/FleetCheck.sln     # unit, architecture, integration (needs Docker running)
dotnet format backend/FleetCheck.sln --verify-no-changes   # back-end lint
cd frontend && npm ci && npm run dev   # Vite dev server, proxies /api to the local API
npm run lint && npm run type-check && npm run test         # front-end checks (Vitest)
npm run screenshots                    # Playwright: the PR screenshots (docs/design-system.md, section 8)
dotnet tool restore --tool-manifest backend/dotnet-tools.json   # dotnet-ef, before a migration
dotnet ef migrations add <Name> -p backend/src/FleetCheck.Infrastructure -s backend/src/FleetCheck.Api   # see docs/database.md
```

Never say tests pass without running them.

## Where things are

```
backend/src/FleetCheck.{Domain,Application,Infrastructure,Api}   layers; Domain references nothing
backend/tests/                         Domain.Tests, Architecture.Tests, Integration.Tests
frontend/src/modules/<feature>/        pages, components, api, composables, tests per feature
frontend/src/shared/                   shared components, composables, http client
SPEC.md                                index of specs/: one file per feature (what, API, acceptance criteria)
docs/process.md                        how a feature goes from spec to merge; review; bug triage; agent log
docs/core-rules.md                     full text of the hard rules below (read before code in that area)
docs/iterations.md                     Demo v1 tasks, After Demo v1, known issues
docs/agent-log.md                      latest 20 agent mistakes and their guards (older: docs/archive/)
```

## Coding standards (most are enforced by tests and lint)

- `docs/backend.md`: read before writing back-end code.
- `docs/frontend.md`: read before writing front-end code.
- `docs/database.md`: read before a schema or migration change.
- `docs/design-system.md`: read before changing UI or styling.

## Hard rules

- **Tenant isolation.** The tenant comes from `ICurrentTenant` only, never from a body, query or route (except the platform endpoints of SPEC 7.1 rule 1). Tenant-owned entities implement `ITenantOwned`; `IgnoreQueryFilters()` only in `PlatformQuery` and `SignInLookup`. Load every referenced ID through the filtered context; another tenant's record is 404. Jobs run in `TenantScope.For`. Every endpoint with tenant data has a cross-tenant test. Full rules: `docs/core-rules.md`.
- **Permissions.** Every endpoint has `[Authorize(Policy = "<permission>")]`, or `[AllowAnonymous]` with a comment why, or is on the signed-in-only allow-list in `Architecture.Tests`. The UI hiding a button is not a check.
- **Compliance engine.** Rules are pure functions of facts, records, parameters and the evaluation date: no clock, database, HTTP or logging. Each cites its source. Never compare dates with kilometres. A printed expiry on a record is never recalculated (FR-C4a). Do not invent regulation: if a detail is not in `specs/compliance-engine.md` or a cited source, ask.
- **Dates.** Calendar dates are `DateOnly`/`date`; events are UTC `DateTimeOffset`/`timestamptz`. "Today" comes from `IBusinessDate` only.
- **Vehicle status** is three fields (operational stored; compliance and review calculated). Returning to `in_service` is blocked in Domain while under review or a critical obligation is overdue.
- **Layers** are enforced by `Architecture.Tests`. Fix the code, never the test.
- **Front end.** `<script setup lang="ts">`, strict TypeScript, Naive UI and the shared components, all text through vue-i18n, typed client generated from OpenAPI, token in memory only, works at 360 px.
- **Migrations.** One per change, clear name, never edit a merged one.
- Keep it simple: no new library, pattern or abstraction unless the task needs it; ask first. Comments and docs in English; comment the reasoning on non-obvious logic.

## How to work

1. Before a feature: write or update its file in `specs/` (what it does, the API, acceptance criteria) and a short plan. Hugo reviews that once; then implement without further rules PRs.
2. One PR = one complete, user-visible feature: API, UI and tests together, roughly 300 to 800 lines. No A/B/C splits. Tick the task in `docs/iterations.md` and add any known issue or agent-log entry in the same PR; no separate bookkeeping PRs.
3. Build against the real API. The existing mock screens stay as they are; new screens get no MSW handlers.
4. Tests first, from the acceptance criteria. Rules: from the rule text, with edge cases. Endpoints: with a cross-tenant test.
5. Hooks format and lint each edited file and run the tests before `gh pr create`. Before every push still run the full chain (Commands).
6. Reviewer (`.claude/agents/reviewer.md`, fresh agent, never a fork) only for PRs touching sign-in, permissions, tenant isolation or money: one round by default, at most two; post each report on the PR. Every other PR merges on green CI. Details: `docs/process.md`.
7. Rule changes (this file, `specs/` outside a feature's own spec, `.claude/`, rule docs) are batched in one PR a week, which Hugo merges.
8. Summarise when done: what changed, which requirement IDs, which tests, anything left open.

## Merging

You may squash-merge your own PR when CI is green on its last commit, it changes only what its task asks, no test was deleted, skipped or weakened, and, if it was reviewed, the last report has no must-fix and is posted on the PR. After merging: pull `main`, delete the branch, check the deploy and `/api/health`.

Stop and ask Hugo to merge instead when the PR changes `CLAUDE.md`, `SPEC.md` or `specs/` (beyond the feature's own spec file), `.claude/`, or the rule docs; changes infrastructure or secrets (`infra/`, `.github/workflows/`, Dockerfiles, `compose.yaml`, Nginx, any secret); has a migration that drops or renames a column or table, or updates or deletes existing rows; adds a package; or CI was red and you are not sure why.

## Bugs and proofs

Fix now only: a bug a visitor can hit through normal use, a security or tenant isolation hole, data loss or wrong data written, or an API problem a screen depends on. Everything else goes on the known-issues list. Break-and-revert proofs only for tenant isolation checks (`docs/process.md`).

## Never

- Commit secrets, `.env` files, real customer data, or a fixed password for any platform user (the mock-only Super Admin is the one exception).
- Take `tenantId` from client input, or use `IgnoreQueryFilters()` outside `PlatformQuery` and `SignInLookup`.
- Call the system clock inside Domain.
- Skip, delete or weaken a test, or mark one as flaky, to make CI pass.
- Edit a merged migration, push to `main` directly, or change `SPEC.md`, `specs/` rules or this file without being asked.
