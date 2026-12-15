# Iterations

History up to 2026-12-10 (I0, I1, review rounds, open questions, notes for later): `docs/archive/iterations-2026-12.md`.

## Current: Organisations, users and roles

Goal: the Super Admin manages organisations and their Org Admins; an Org Admin manages their own organisation's people and roles; roles are made of permissions by menu and function; a driver sees only their assigned vehicles. Design approved by Hugo on 2026-12-12 (roles found in Samsara, Geotab and Fleetio; RuoYi's role-menu tree and tenant packages; designs borrowed, no code or library taken). Specs: `specs/roles-and-permissions.md` (3.4), `specs/organisations-and-subscriptions.md`, `specs/users.md`.

Exit check: on the live site, the Super Admin creates an organisation and its first Org Admin; that admin signs in, adds a Fleet Manager user and a Driver user, adds a driver, links that driver to the Driver user, assigns a vehicle to that driver, and edits a role; that user sees only that vehicle.

- [x] 1. Organisations on real data: list, detail, create with the first Org Admin (temporary password), edit, status. The existing screens move from mock data to the API. No subscription yet.
- [x] 2. Users of the own organisation (Org Admin): list, create, edit, roles, disable and enable, reset password, with the fixed roles.
- [x] 3. The Super Admin manages an organisation's users from its page: add an Org Admin, reset a password, disable and enable.
- [x] 4. Editable roles: the permission catalogue grouped by menu and function, role templates (Super Admin), each organisation's own roles copied from them (migration for the existing two), the role editor for both, buttons hidden by permission, the Fleet Manager and Compliance Auditor templates. The catalogue and the templates include `vehicle:assign` (its screens come in task 5), and Organisation User loses `driver:read`. No vehicle scope yet, in the data or the role editor: every role reaches all vehicles until task 5.
- [x] 5. Drivers (name and optional linked user), vehicle assignment to drivers with dates and history, and the vehicle scope: the role's scope field, its enforcement and the Driver role template arrive together. A migration copies the Driver role into every existing organisation; it changes data, so Hugo reviews and merges it. Spec: `specs/vehicles.md` (FR-V4), `specs/roles-and-permissions.md` (3.4, 3.6).
  - [x] Part 1: drivers, assignments with history, records and readings by an assigned driver's user, the screens and the demo drivers (#126).
  - [x] Part 2: the vehicle scope and the Driver role, with its migration (#127). The exit check on the live site follows its deploy.
  - [x] Fix found by the exit check: the add-user form no longer ticks Organisation User, which gave a new Driver user every vehicle (#128).

## Next (approved 2026-12-13): vehicle log

Goal: everyone can see who added each record; a driver returns a vehicle and writes down fuel, charging, repairs and other costs on their phone; in the local deployment they add a photo of the receipt. Spec: `specs/maintenance-and-usage.md`, "Vehicle log".

Exit check: on the live site, a driver adds a fuel entry and a failed WoF, the Fleet Manager sees both and the total, and the driver returns the vehicle. On the local stack, the driver also adds a photo of the receipt and the Fleet Manager opens it.

- [x] 1. Who added each record and reading, and who assigned and ended each assignment; returning a vehicle (`vehicle:return`, with a migration Hugo merges); inspection result, place and reading on compliance records, and the to-do for a failed one.
- [x] 2. Log entries and costs: the Add entry form, the Log card, the Costs and Maintenance pages, the next service reminder; the Driver role's new permissions (migration, Hugo merges).
- [x] 3. Receipts and photos on a local disk folder, off on the live site, with a size limit the Super Admin sets for each organisation (1 MB at first) (`compose.yaml`, Dockerfile and Nginx: Hugo merges).

## Next (asked for by Hugo, 2026-12-14): known issues, vehicle photos, driver licences

Specs: `specs/vehicles.md`, "Vehicle photos" and "Driver licences and their reminder". In this order:

- [x] 1. Known issues, one PR per group: what a user can meet (#133), then logs and races, then missing tests and wording.
- [x] 2. Vehicle photos, in the local deployment only: on the Add vehicle form, the list and the vehicle page (Nginx and a migration: Hugo merges).
- [x] 3. Driver licences: a driver adds their own, with a to-do before it expires, and no new vehicle once it has; also on the live site (migration: Hugo merges).

## Phase 1 release of the public demo (asked for by Hugo, 2026-12-14)

- [x] 1. A public page with an interest form, a working product name set in one place, the limits of the shared demo, and a shared Driver account. Specs: `specs/landing.md`, `specs/demo-data.md`; names: `docs/phase-1/rename-map.md` (infrastructure and Nginx: Hugo merges).
- [x] 2. With it, from walking through the demo: the distance left in the vehicle list and on the due items, with the age of the reading and a button to add what is missing; "Planned" beside menu entries not built yet; no breadcrumb on phones; no $0.00 total while a list loads; ended assignments may overlap.
- [x] 3. The source available licence, with how to ask for permission, contribution and security notes, and the third-party licences in both images (Dockerfile: Hugo merges).
- [x] 4. Public Edition v1.0.0: the logo and tagline, the public page without a form for registering interest, a path through the demo, the banner on error pages, pictures from a script, `README.md` rewritten with its details in `docs/running.md`, `docs/architecture.md`, `CHANGELOG.md`. From here the public edition is feature-frozen: fixes only.
- [x] 5. A shorter wake-up at no cost: Nginx and the API as two containers of one Container App, an API image compiled ahead of time, and a page that asks again while the API starts (`infra/`, Dockerfile: Hugo merges). After the deploy, Hugo deletes the old `fleetcheck-api` app (`docs/running.md`).
- [x] 6. Release polish for v1.0.0 (Hugo, 2026-12-15): the menu leaves out the pages not built yet (their routes, Coming soon page and specs stay), the pictures on the public page taken again, and the CHANGELOG dated.

## Demo v1 (done)

Goal: an Org Admin signs in on the live site, sees vehicles with their WoF, CoF, RUC and registration status, sees what is due soon on the dashboard and to-dos, and opens a vehicle to see its dates and history. Nothing else until that works on the live site.

Exit check: on the live site, signed in as each shared test organisation's Org Admin, the walkthrough in `specs/demo-data.md` works end to end.

One task is one PR: API, UI and tests together (`docs/process.md`). Before each task, its spec file is written or updated and Hugo reviews it once. Tasks proposed on 2026-12-10 and approved by Hugo on 2026-12-11:

- [x] 1. Vehicles list and detail: vehicle, compliance record and odometer reading tables; `GET /api/vehicles`, `GET /api/vehicles/{id}`; the Vehicles page and the vehicle page with its records and readings. Spec: `specs/vehicles.md`, Demo v1, part 1.
- [x] 2. Create and edit a vehicle, add compliance records and odometer readings, change the operational status. Spec: `specs/vehicles.md`, Demo v1, part 2.
- [x] 3. Compliance engine for WoF, CoF, RUC and registration (NZ, and NSW registration): due items, compliance status, not road legal, recalculated on every change and daily; shown on the list and vehicle page. Spec: `specs/compliance-engine.md`, Demo v1.
- [x] 4. Dashboard and to-dos on real data: `GET /api/dashboard`, to-dos created and closed from due items, the dashboard and To-dos pages. Specs: `specs/dashboard.md` and `specs/todos.md`, Demo v1.
- [x] 5. Realistic demo data and README: vehicles and records for both shared test organisations that tell the demo story, the walkthrough, and the README. Spec: `specs/demo-data.md`.

## Rule changes for this week

Proposed changes to `CLAUDE.md`, `specs/` outside a feature's own spec, `.claude/` and the rule docs, sent together in one PR a week (`docs/process.md`, Rule changes). Week of 2026-12-12: the rules PR after #113 (demo reseed exception, record permissions, stale facts).

- From task 4: `GET /api/permissions` is signed-in only but not about the caller's own account (it is the same for everyone and holds no organisation's data; specs/roles-and-permissions.md, 3.4). Add it to the list in `docs/backend.md` and to the exception in `docs/core-rules.md`.
- From task 5: the demo reseed also deletes and rewrites the two shared test organisations' drivers and assignments. `docs/database.md` names only vehicles, records, readings and due items in the exception to "no physical delete": add the two.
- From task 5: vehicles, records, readings, due items and to-dos are read for a screen only through `VisibleVehicles` (specs/roles-and-permissions.md, 3.6; enforced by `VehicleScopeTests` in `Architecture.Tests`). Add it to `docs/core-rules.md` and `docs/backend.md`.

- From the vehicle log: `specs/roles-and-permissions.md` (3.4 and 3.6) lists `vehicle:return` and the Driver template's permissions with it, and its costs and maintenance permissions; `specs/todos.md` names the source `failed_inspection`; `docs/database.md`, the demo reseed exception, also names log entries, attachments and their files; `specs/backend-architecture.md` (7.1, Files): a file is sent through the API after the checks of its owner, with no link; `CLAUDE.md`, Goal now.
- From the known-issues fixes: `specs/maintenance-and-usage.md` (Vehicle log, task 1): a failed inspection's to-do is dismissed when the vehicle then needs the other inspection instead (WoF or CoF), and one entered for an inspection the vehicle no longer needs makes none. `GET /api/auth/me` gives `timeZone`, the organisation's (null for a platform user), for "today" and event times on the pages: `specs/auth.md`.
- From the licence: `docs/backend.md`: a new or updated package also changes `backend/THIRD_PARTY_NOTICES.md`. The front end's list is written by the build; `THIRD_PARTY_NOTICES.md` in the root holds a copy for readers of the source.
- From the exact times: `docs/frontend.md`, Dates: event times are shown to the second (`14 Dec 2026, 9:05:07 am`), and where a page names who did something, it shows when too.

## Later (frozen)

Not started, or stopped part-way. Each keeps its notes in the archive.

- Platform features: subscription and payments screens and the Org Admin `/subscription` page; subscription and payment APIs (an organisation is created without a subscription until then); platform users other than the Super Admin; renewal token feature; visit statistics.
- Auth and security log: anything beyond what exists today (the NUL guard, sign-out and rate-limit edge cases, log retention).
- Rule conflicts and Needs review (FR-C6), vehicle classes and the Compliance rules screens, driver licences, NSW safety check, telematics and the live map, bulk import.
- Known issues fix pass: one PR per area below.
- I1 exit check and its README part (sign-in, shared accounts, roles; whether to keep the test organisations).

## Known issues (not fixed yet)

Logged, not fixed (`docs/process.md`, Bug triage): bugs a visitor cannot hit by using the UI normally, missing tests and wording, grouped by area. Being fixed since 2026-12-14, one PR per group (Hugo): what a user can meet, then logs and races, then missing tests and wording. References such as "#67 round 1" are the PR and review round that found them; `CLAUDE.md` step numbers in them refer to the process before 2026-12-10.

### Organisations, users and roles
- Task 4: a change to a role's permissions is in the audit log, one row per permission given or taken, but not in the security log as a permission change (specs/system-logs.md). Add it when the security log is next changed.
- Task 4: `user_role.role_id` is still written for the copies of templates, so that the previous version works while a new one deploys. Drop it in a later migration.
- Task 4: a visitor of a shared test organisation can add any number of roles, the list is not paged, and the demo reseed does not remove them. Consider a limit, or a clean-up in the reseed.
- Task 1: a refresh refused because the organisation is suspended or cancelled is not written to the security log; specs/system-logs.md (FR-L2) lists it as an event. Only sign-in refusals have a reason today; add a refresh-refused event with its reason when the security log is next changed.
- Task 1: a status change still racing a refresh after three revoke attempts answers 409 and rolls back (`OrganisationUpdates.RevokeSessionsAsync`), but no test covers that path: the race cannot be forced reliably.
- Task 2: the last-Org-Admin and self-change rules live in Application and Infrastructure (`UserUpdates`, `DisableUser`, `ResetUserPassword`), not in Domain: the last-admin count needs a query. Move them behind a Domain service if another write needs them.
- #138 round 1: `docs/backend.md`, "Exception: signed-in only", lists three endpoints as today's, but the allow-list in `EndpointTests` has more (the roles' permission list, and `GET` and `PUT /api/auth/me/licence`). Say only that the list in `EndpointTests` holds them, in the weekly rules PR.

### Demo
- #140 round 1: until the API first answers, the public page and the sign-in page take the demo to be on, so a deployment without demo mode would show the banner and "Try the demo" for about 30 seconds, and for as long as the API fails. No deployment is without demo mode today. Fix it before the first one: show them only once the list of accounts has come, with neutral words while waiting.

### Compliance engine
- Task 3 (NZTA, About RUC, checked 2026-12-11): plug-in petrol hybrids pay RUC at a lower rate, but `fuelType` has one `hybrid` for plug-in and other hybrids, so a light hybrid gets no RUC item; light vehicles on another fuel not taxed at source (other than petrol, CNG or LPG) also pay RUC, but `other` cannot say which. Split the fuel types when the vehicle form is next changed.
- #112 round 1: while the first version with due items deploys, the old revision still takes writes and does not recalculate, so a vehicle it creates has no due items (listed as `ok`) and a record it adds leaves them stale until the next daily run, up to about a day. Recalculate once all traffic is on the new revision (for example a run triggered after the revision switch), with a test of a vehicle written without due items.
- #112 round 1: `docs/backend.md` lists the health check and the two FR-A4 start-up steps as the only places that catch database errors; `ComplianceRecalculation.RunDailyAsync` (like `RefreshTokenCleanup`) catches and logs them per organisation. Add the background jobs to that list in the weekly rule-change PR.

### Requests and error keys
- No NUL in request strings (found while checking #74; decided by Hugo, 2026-12-08; SPEC 7, `docs/backend.md`): `POST /api/auth/login` with the JSON escape for NUL in the email answers 500, because PostgreSQL refuses it in the lookup. One guard where requests are read refuses NUL in every string, passwords included, with 400 and the field named; the field checks of #72 stay as defence in depth. Tests: NUL sent to every string the API description lists gets 400, never 500; an architecture test for the request types the guard does not see. Design review first (authentication); the design is on draft #75, after design round 1. Parked by Hugo, 2026-12-08: a visitor cannot type NUL in the UI.

### Comment and doc wording (docs and comments only)
- #79 round 1: the comment on the deploy step "Check the FleetAdmin secrets" (`.github/workflows/main.yml`) says it does the same checks as `FleetAdminOptions.Validator`, but it counts the email in code points, not UTF-16 units, and Python's white space and lower-casing differ from .NET's for a few characters; count in UTF-16 units, or say "the same checks for ordinary values" (Hugo merges: workflow).
- #86 design round 1: SPEC 7.2 lists no `page`/`pageSize` and no order for the Org Admin's `GET /api/subscription/history` and `/payments`, where the platform versions have both (newest first) and `docs/backend.md` pages every list; add them (Hugo merges: SPEC).
- #88 design round 2: SPEC 6.3 (No stale entry) says "when an API task builds an endpoint, the test fails until the list is updated", which does not hold for a resource listed whole: its endpoints are already listed, and only its API task takes it off (Hugo merges: SPEC). Limit the sentence to endpoints not listed whole, or have the test fail once every endpoint the "not finished" entry still names is in `backend/openapi.json`.
- #79 round 1: `CLAUDE.md` (Tenant isolation) lists "the start-up check that no organisation user has FleetAdmin's email" as a `PlatformQuery` use, but `FleetAdminCreator` checks each organisation inside `TenantScope.For` instead; propose dropping that parenthetical (Hugo changes `CLAUDE.md`).
