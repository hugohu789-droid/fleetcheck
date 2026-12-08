# CLAUDE.md

Instructions for AI coding agents working on FleetCheck. Read this file and `SPEC.md` before any change. `SPEC.md` says what to build; this file says how. If they disagree, stop and ask.

## Project in one paragraph

FleetCheck is a multi-tenant fleet compliance web app: it works out which rules (WoF, CoF, Rego, RUC, NSW safety check, licences) apply to each vehicle and warns before anything falls due. Back end: ASP.NET Core (.NET 10 LTS), EF Core, PostgreSQL. Front end: Vue 3, TypeScript, Vite, Naive UI. Hosting: Nginx and API containers on Azure Container Apps, Neon PostgreSQL. The current target is the demo release (SPEC 2.1); the current iteration is listed in `docs/iterations.md`.

## Commands

```bash
docker compose up                      # whole stack: postgres, api, nginx (http://localhost:8080)
dotnet build backend/FleetCheck.sln
dotnet test backend/FleetCheck.sln     # unit, architecture and integration tests (needs Docker for Testcontainers)
dotnet format backend/FleetCheck.sln --verify-no-changes   # back-end lint (.editorconfig); run before every push
cd frontend && npm ci
npm run dev                            # Vite dev server, proxies /api to the local API
npm run dev:mock                       # front end alone with MSW mock data (VITE_USE_MOCK=true)
npm run lint && npm run type-check
npm run test                           # Vitest
npm run test:e2e                       # Playwright
dotnet tool restore --tool-manifest backend/dotnet-tools.json   # once: installs dotnet-ef
dotnet ef migrations add <Name> -p backend/src/FleetCheck.Infrastructure -s backend/src/FleetCheck.Api   # then dotnet format; see docs/database.md
```

Run the relevant tests before saying a task is finished. Never say tests pass without running them.

## Repository layout

```
backend/src/FleetCheck.Domain          entities, value objects, compliance engine, rule packs; no project references
backend/src/FleetCheck.Application     use cases, DTOs, FluentValidation validators, interfaces
backend/src/FleetCheck.Infrastructure  EF Core DbContext, migrations, repositories, jobs, telematics adapters
backend/src/FleetCheck.Api             controllers, auth, policies, SignalR hub, webhook endpoint
backend/src/FleetCheck.Simulator       vehicle simulator (separate service, calls the public webhook)
backend/tests/*                        Domain.Tests, Architecture.Tests, Integration.Tests
frontend/src/modules/<feature>/        pages, components, api, store, types, tests per feature
frontend/src/shared/                   shared components, composables, directives, http client
.claude/agents/reviewer.md             pre-merge reviewer subagent (How to work on a task, steps 3 and 7 to 10)
docs/agent-log.md                      agent mistakes and the guard added for each
docs/backend.md                        back-end coding standards
docs/database.md                       database conventions: names, keys, types, deletes, migrations
docs/design-system.md                  how the app looks: colour, type, layout, menu, core screens
docs/frontend.md                       front-end coding standards
docs/iterations.md                     current iteration and its task list
```

## Back-end rules

Read `docs/backend.md` (coding standards: endpoints, handlers, DTOs, async, logging, banned APIs) before writing back-end code.

### Layers
- Domain references nothing. Application references Domain. Infrastructure references Application and Domain. Api references Application (and Infrastructure only in `Program.cs` for registration).
- Controllers are thin: validate, call one use case, return. No `DbContext` in controllers.
- Business rules live in Domain, not in controllers, EF configurations or the front end.
- These rules are enforced by `Architecture.Tests`. Do not weaken or skip an architecture test to make a build pass; fix the code.

### Tenant isolation (SPEC 7.1). Read this before touching any data access.
- The current tenant comes from `ICurrentTenant`, which reads the token (or, for webhooks, the API key). Never accept `tenantId` from a request body, query string or route. DTOs must not have a `TenantId` property.
- The one exception (SPEC 7.1 rule 1): every Super Admin endpoint under `/api/platform/organisations/{organisationId}/...`, and only those, each with a platform-only permission. Creating an organisation (SPEC FR-T5) creates it, then its first Org Admin and subscription inside `TenantScope.For` the new organisation, in the same transaction. The organisation is loaded first (404 if missing), the work runs inside `TenantScope.For` it, and every record ID is loaded inside that scope (another organisation's record is 404). Each has tests: an organisation user's token gets 403, and a record of organisation X addressed under Y gets 404 and stays unchanged.
- Every tenant-owned entity implements `ITenantOwned` and gets the global query filter. `TenantId` is set in `SaveChanges` from `ICurrentTenant`, never from input.
- `IgnoreQueryFilters()` may only be called inside `PlatformQuery` (Super Admin features, including the start-up check that no organisation user has FleetAdmin's email, SPEC FR-A4) and `SignInLookup` (sign-in: by email, returning only ID, organisation, password hash and status; by refresh-token hash, returning only token ID, user, organisation, family, expiry and revoked state). Anything done with what it finds runs inside `TenantScope.For` that organisation. Anywhere else fails the architecture test.
- When a request refers to another record by ID (vehicle, driver, device, user, class), load it through the filtered context and return 404 if it is not found. Never link by a raw ID without loading it.
- Background jobs, imports and the telematics processor must run inside `TenantScope.For(tenantId)`. Code that reads tenant data with no tenant context must throw, not return everything.
- A record from another tenant returns 404, never 403.
- Every new endpoint that reads or writes tenant data needs a cross-tenant test in `Integration.Tests/TenantIsolation`.
- A cross-tenant test forges the strongest request it can: the current tenant's own ID, the other tenant's record ID and that record's real row version, not only the obvious attack.

### Permissions
- Every endpoint has `[Authorize(Policy = "<permission>")]` or an explicit `[AllowAnonymous]` with a comment saying why. Hiding a button in the UI is not a permission check.
- The one exception: an endpoint that needs only a signed-in user, about their own account (`/api/auth/me`, and later logout and changing one's own password), has plain `[Authorize]` and is listed by name, with its reason, on the signed-in-only allow-list in `Architecture.Tests/EndpointTests`. The test fails any other endpoint with plain `[Authorize]`, and any list entry that is not such an endpoint.

### Compliance engine
- Rules are pure functions of (vehicle facts, records, rule version parameters, evaluation date). No `DateTime.Now`, `DateTimeOffset.UtcNow`, clock, database, HTTP or logging calls inside rules.
- Every rule cites its source (URL and date checked) in a comment and in its tests.
- Rule relationships are declared (`replaces`, cumulative, exclusive group), never inferred from the jurisdiction level. Only exclusive conflicts and multiple class matches raise Needs review (SPEC FR-C6).
- A due item can have date, distance and hours limits. Keep them separate; never compare a date with kilometres.
- A date stored on a compliance record (printed expiry) is never changed by recalculation (FR-C4a).
- Do not invent regulation. If a rule detail is not in SPEC section 9 or a cited source, stop and ask.

### Dates and times
- Calendar dates (expiry, first registration, effective dates): `DateOnly` in C#, `date` in PostgreSQL.
- Events (readings, sign-ins, audit): `DateTimeOffset` in UTC, `timestamptz` in PostgreSQL.
- "Today" is calculated once, from the organisation's time zone, through `IBusinessDate`, and passed in. Do not call the system clock anywhere else.

### Vehicle status
- Three fields: operational status (stored), compliance status and review status (calculated). Do not merge them into one enum.
- Moving a vehicle to `in_service` must fail while it is under review or a critical obligation is overdue. Enforce this in Domain, not only in the UI.

### Telematics
- Webhook: verify HMAC over body and timestamp; reject if older than the window; ignore event IDs already seen (unique index). Organisation comes from the API key; the device must belong to it.
- A late event never overwrites a newer live state. A lower odometer is rejected and logged. Points with implied speed above the limit are marked as anomalies and not used for distance.
- The simulator must send data through the real webhook with real signing. Never write simulated data straight into the database.
- SignalR groups are assigned by the server from the token. Clients never send a group name.

### Data and migrations
- Follow `docs/database.md` (names, keys, types, foreign keys, migrations, seed data).
- `snake_case` tables and columns, UUID keys, audit columns, row version on tenant-owned tables.
- One migration per change, with a clear name. Never edit a migration that has been merged; add a new one.
- Use `jsonb` only where SPEC says so (extra attributes, rule parameters, settings).
- When a rule relies on a value stored on new rows, check and test the rows written before the change and the rows the old version writes during the deploy.

### Errors and logging
- Return RFC 7807 problem details. Validation errors list the fields.
- Use Serilog structured logging with the correlation ID. Never log tokens, passwords, API keys or full request bodies from webhooks.

## Front-end rules

Read `docs/frontend.md` (coding standards: list pages, page states, forms, data fetching, dates, statuses, accessibility, tests) before writing front-end code, and `docs/design-system.md` (colour, type, layout, menu, core screens) before changing what users see. Build only what it marks "now"; a part marked "with its task" is built by that task.

- Vue 3 `<script setup lang="ts">`, Composition API, strict TypeScript. No `any` unless commented why.
- Each feature lives in `src/modules/<feature>`. A module may import from `shared/` but not from another module's internals.
- API calls go through the typed client in `shared/api`. Types are generated from the OpenAPI document; do not hand-write duplicate DTO types. The one exception is an endpoint not built yet (mock first, SPEC 6.3): its contract is written in SPEC first, and its hand-written types live in the module's `types.ts`, marked as temporary, until the endpoint is built; then they are deleted and the generated types used (`docs/frontend.md`).
- Every new API call needs an MSW handler in `src/mocks` using the same types, so mock mode keeps working. On the live site only calls to endpoints not built yet are mocked (and every endpoint of a resource listed whole, SPEC 6.3), and a page that uses one shows the sample-data banner (SPEC 6.3).
- The access token is kept in memory only. Never store tokens in `localStorage` or `sessionStorage`.
- Use Naive UI components and the shared components (`DataTable`, `PageHeader`, `FormDrawer`, `StatusTag`) before writing new ones. Colours come from the theme, so light and dark both work.
- All UI text goes through vue-i18n keys from the start, even though only English exists.
- Use `v-permission` for buttons and the route guard for pages, but remember the back end is the real check.
- Pages must work at 360 px wide.

## Code style

- Write code comments, commit messages and docs in English.
- Comment the reasoning on non-obvious logic (rules, date maths, tenant handling, conflict resolution), not what each line does.
- Keep it simple. No new library, pattern or abstraction unless the task needs it; if you think one is needed, say so and ask first.
- Do not add features the task did not ask for.
- A comment or doc that says later code inherits a rule names the code that enforces it, and a test shows it; a helper nobody calls is not enforcement.

## How to work on a task

1. Read the task, the SPEC requirement IDs it names, and the relevant code. If the requirement is unclear or seems wrong, ask before writing code.
2. One concern per PR: when the task has more than one behaviour that could be reviewed on its own, split it into separate PRs, one behaviour each. The one exception is an area's known-issues fix pass (step 9).
3. Design first, when the task touches concurrency (locks, races, more than one writer to the same rows), security (authentication, tokens, permissions, tenant isolation, secrets) or money (subscriptions, payments, refunds): write the design in the PR description before any code (what is locked, in which order, what each failure does, what a caller or attacker controls), open the PR as a draft, and run the reviewer on that design (step 7). The design review is a separate stage, with its own limit of 2 rounds: if the design still has a must-fix after round 2, stop and ask me. Write code only when the design review has no must-fix. Tasks that touch none of these (features, UI, styling, menus) have no design review and go straight to the review of the code.
4. Write or update the tests first from the SPEC text (rules: from the published rule text; endpoints: including a cross-tenant test).
5. Make the smallest change that makes the tests pass.
6. Run back-end lint (`dotnet format backend/FleetCheck.sln --verify-no-changes`) and tests, front-end lint, type check and unit tests, before every push. Fix failures; do not delete, skip or loosen a test to get green. Push, and wait for CI to be green.
7. Run the `reviewer` subagent (`.claude/agents/reviewer.md`) as a fresh agent, never a fork. Round 1: give it only the PR number, the base and head refs, and the task line from `docs/iterations.md` (for a design review, also the design text from the PR description). Rounds 2 and later: also give it the previous round's report, exactly as posted on the PR, and the head it reviewed; it reviews only the commits since then and whether the previous findings are fixed. Between rounds, add commits; do not rebase or force-push. Do not tell it how the code was written or what you think of it.
8. Post each round's report on the PR as a comment. Must-fix findings are only those the reviewer's definition allows (`.claude/agents/reviewer.md`, Report). Fix every must-fix, push, wait for CI, and run the next round. A feature PR (one for a task that adds or connects a feature, a screen or an API, not a bug fix or a known-issues fix pass) has at most 2 rounds: after round 2, if a must-fix remains, stop and ask me. Any other PR has at most 3: after round 3, if a must-fix remains, stop and ask me. No exceptions, whatever the finding's size. Design-review rounds (step 3) do not count toward these limits; the first review of the code is round 1, of the full diff. If you disagree with a must-fix, you may not dismiss it yourself: explain why in a PR comment and stop for me.
9. Should-fix findings do not block the merge and are not fixed in the PR. Two exceptions, because Merging allows neither: work beyond the task is removed, and a deleted, skipped or weakened test is restored, before the final review. If either is first found in the PR's last allowed round (step 8), stop and ask me. The reviewer labels each should-fix bug, missing test, wording or SPEC gap (`.claude/agents/reviewer.md`, Report), and the label says where it goes:
   - bug: triaged (Bug triage, below). A bug to fix now is added as a task right after the current one in `docs/iterations.md` and fixed in the next PR, its own small PR; not queued. Any other bug goes on the known-issues list;
   - SPEC gap: added to the line of the next task it affects in `docs/iterations.md`, and settled in that task's design review (or its rules PR); not on the known-issues list;
   - missing test or wording: on the known-issues list.

   The known-issues list is "Known issues (not fixed yet)" in `docs/iterations.md`, grouped by area (a feature such as users or the security log, or comment and doc wording). No PR fixes known issues until the feature tasks in `docs/iterations.md` are done; then one fix pass per area, one area per PR, before the README and the exit check.
10. When no must-fix remains, post the reviewer's final report on the PR as a comment. The PR then gets no more commits.
11. After the PR merges, in the next PR (as for ticking the task): place its should-fix findings by their label (step 9), with the PR number, add its review rounds to the rounds line there, and write one entry in `docs/agent-log.md` covering every real mistake found across its rounds. A real mistake is a defect in the code, tests or docs, not a matter of style.
12. Summarise: what changed, which requirement IDs, which tests were added, what the reviewer found and how it was fixed, anything left open.

When code handles a concurrency conflict in one write path, check every other write path to the same rows for the same conflict.

A test that waits for a service waits for a readiness check (a healthcheck, `--wait`, a retry on every error), never for a fixed sleep or for the container merely having started.

Work in small slices: one requirement or a part of one per pull request, and one concern per pull request (step 2).

## Bug triage

A bug, however found (review, a test, CI, by hand), is fixed now only when it is one of these:
- a bug a visitor can hit through the UI with normal use: an error page, a 500, wrong data shown, a control that does nothing;
- a security or tenant isolation hole;
- data loss, or wrong data written;
- an API problem a screen depends on (such as the casing of validation error keys).

Everything else is logged on the known-issues list (step 9), not fixed: input only a crafted request can send (control characters, malformed versions, huge numbers), missing log rows, comment and doc wording, missing edge-case tests. The test: can it happen by using the UI normally?

## Break proofs

A break-and-revert proof (break a check to show its test fails, then restore it) is needed only for a security check: authentication, tokens, permissions, tenant isolation, secrets. Other changes rely on their tests and the reviewer's check that the tests would fail if the code were wrong.

Before a break-and-revert proof, commit the fix, or make the break in a stash or a temporary branch; never break and revert by editing the working tree back and forth.

Never stop a break-proof run part-way; if one is stopped, check that no proof process is still running and that `git status` is clean before the next run.

## Definition of done

A task is done only when all of these hold:
- It meets the SPEC requirement IDs named in the task, and nothing beyond them.
- New logic has tests; tenant data access has a cross-tenant test; rules have tests from the rule text, including edge cases. A should-fix finding on the known-issues list (step 9) does not stop the task from being done.
- All tests, lint, type check and architecture tests pass locally and in CI.
- Mock mode still works for any new front-end screen.
- No secrets, connection strings or keys in the code or config files committed to the repository.
- README or docs are updated if commands, configuration or behaviour changed.

## Merging

- You may merge your own pull request (squash) only when all of these hold:
  - CI is green on the PR's last commit;
  - the reviewer's last report, on that commit, has no must-fix, and it is posted on the PR;
  - the PR changes only what the current task in `docs/iterations.md` asks for;
  - no test was deleted, skipped or weakened.

  This includes PRs that change authentication, permissions or tenant isolation code, and additive migrations (new tables, columns, indexes, constraints or seed rows).
- Do not merge; stop and ask me instead, when the PR:
  - changes `CLAUDE.md`, `SPEC.md`, `.claude/agents/`, or the rules in `docs/backend.md`, `docs/frontend.md`, `docs/database.md` or `docs/design-system.md`. Ticking a task in `docs/iterations.md` and adding to `docs/agent-log.md` are not rule changes;
  - changes infrastructure or secrets: `infra/`, `.github/workflows/`, Dockerfiles, `compose.yaml`, the Nginx config, or any GitHub or Container Apps secret;
  - has a migration that drops or renames a column or table, or that updates or deletes existing rows;
  - adds a new package;
  - or CI was red at any point and you are not sure why.
- After merging: delete the branch, pull `main`, tick the task in `docs/iterations.md`, then start the next task.
- At the end of each iteration, stop and wait for my review before starting the next iteration.

## Never do this

- Commit secrets, `.env` files or real customer data, or a fixed password for any platform user, in code, seed data or config (SPEC FR-A4); the mock-only Super Admin of SPEC 6.3 is the one exception.
- Take `tenantId` from client input (outside the platform endpoints of SPEC 7.1 rule 1's exception), or use `IgnoreQueryFilters()` outside `PlatformQuery` and `SignInLookup`.
- Call the system clock inside Domain.
- Skip, delete or weaken a test, or mark one as flaky, to make CI pass.
- Edit a merged migration.
- Change `SPEC.md` or this file without being asked. Propose the change instead.
- Push to `main` directly.

## Agent log

When mistakes made by an agent are found (by a test, by CI, or in review), add one entry per pull request to `docs/agent-log.md`, after the pull request merges, covering all of them; not one entry or commit per review round:

```
## YYYY-MM-DD Short title
- What happened: the mistake, and the commit or PR where it appeared.
- How it was caught: test, CI step or review.
- Fix: commit link.
- Guard added: the test, architecture rule, lint rule or CLAUDE.md line that now prevents it.
```

If a guard belongs in this file, propose the exact line to add.
