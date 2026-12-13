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

- [ ] 1. Known issues, one PR per group: what a user can meet (#133), then logs and races, then missing tests and wording.
- [ ] 2. Vehicle photos, in the local deployment only: on the Add vehicle form, the list and the vehicle page (Nginx and a migration: Hugo merges).
- [ ] 3. Driver licences: a driver adds their own, with a to-do before it expires, and no new vehicle once it has; also on the live site (migration: Hugo merges).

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

## Later (frozen)

Not started, or stopped part-way. Each keeps its notes in the archive.

- Platform features: subscription and payments screens and the Org Admin `/subscription` page; subscription and payment APIs (an organisation is created without a subscription until then); platform users other than the Super Admin; renewal token feature; visit statistics.
- Auth and security log: anything beyond what exists today (the NUL guard, sign-out and rate-limit edge cases, log retention).
- Rule conflicts and Needs review (FR-C6), vehicle classes and the Compliance rules screens, driver licences, NSW safety check, telematics and the live map, bulk import.
- Known issues fix pass: one PR per area below.
- I1 exit check and its README part (sign-in, shared accounts, roles; whether to keep the test organisations).

## Known issues (not fixed yet)

Logged, not fixed (`docs/process.md`, Bug triage): bugs a visitor cannot hit by using the UI normally, missing tests and wording, grouped by area. They wait until after Demo v1. References such as "#67 round 1" are the PR and review round that found them; `CLAUDE.md` step numbers in them refer to the process before 2026-12-10.

### Organisations, users and roles
- Task 4: a change to a role's permissions is in the audit log, one row per permission given or taken, but not in the security log as a permission change (specs/system-logs.md). Add it when the security log is next changed.
- Task 4: `user_role.role_id` is still written for the copies of templates, so that the previous version works while a new one deploys. Drop it in a later migration.
- Task 4: a visitor of a shared test organisation can add any number of roles, the list is not paged, and the demo reseed does not remove them. Consider a limit, or a clean-up in the reseed.
- Task 4: two Super Admins adding the same permission to a template at the same moment may get a 500 instead of a 409 (`RoleTemplates.UpdateAsync` takes no lock; read in the code, not reproduced). No wrong data is written.
- Task 4: leaving the role editor with unsaved changes does not warn.
- Task 5: the front end does not know the organisation's time zone (`shared/utils/dates.ts`), so for an organisation on Sydney time the assign and end forms show tomorrow's date from 22:00 to midnight. The right date is stored, since an unchanged date is left to the API.
- Task 5: an organisation with its own role named "Driver" has two roles of that name after the migration; the list tells them apart by "Built-in", the user form does not. Saving either then asks for another name.
- Task 3: `LoginPage.spec.ts` failed five tests on 2026-12-13, right after the back-end tests on a busy machine, then passed alone and in a full run: its `vi.waitFor` calls have the default limit of 1 second. `navigation.spec.ts` ("a password change the API asks for mid-session") failed once, probably the same way, with the back-end tests running beside it. Give them a longer limit, as the test apps have since vehicle log 3 (`pageLoad` in `openApp.ts`).
- #123 round 1: in `UserList.vue`, a search typed on one organisation's page less than 300 ms before moving to another by browser history can open the other's list filtered by it (read in the code, not reproduced).
- Task 1: a refresh refused because the organisation is suspended or cancelled is not written to the security log; specs/system-logs.md (FR-L2) lists it as an event. Only sign-in refusals have a reason today; add a refresh-refused event with its reason when the security log is next changed.
- Task 1: a status change still racing a refresh after three revoke attempts answers 409 and rolls back (`OrganisationUpdates.RevokeSessionsAsync`), but no test covers that path: the race cannot be forced reliably.
- Task 1: the audit log does not record the organisation's contact and addresses: they are EF complex properties, and `AuditLogInterceptor` walks only scalar properties, so an edit of only an address writes no audit row (FR-L1). Walk the complex properties too, with a test that edits only an address.
- Task 2: the last-Org-Admin and self-change rules live in Application and Infrastructure (`UserUpdates`, `DisableUser`, `ResetUserPassword`), not in Domain: the last-admin count needs a query. Move them behind a Domain service if another write needs them.
- Task 2: `AppUser.Rename` is only used by tests now (`UpdateProfile` replaced it in the API); remove it, and its tests, when `AppUser` is next changed.

### Compliance engine
- Task 3 (NZTA, About RUC, checked 2026-12-11): plug-in petrol hybrids pay RUC at a lower rate, but `fuelType` has one `hybrid` for plug-in and other hybrids, so a light hybrid gets no RUC item; light vehicles on another fuel not taxed at source (other than petrol, CNG or LPG) also pay RUC, but `other` cannot say which. Split the fuel types when the vehicle form is next changed.
- #112 round 1: while the first version with due items deploys, the old revision still takes writes and does not recalculate, so a vehicle it creates has no due items (listed as `ok`) and a record it adds leaves them stale until the next daily run, up to about a day. Recalculate once all traffic is on the new revision (for example a run triggered after the revision switch), with a test of a vehicle written without due items.
- #112 round 1: `docs/backend.md` lists the health check and the two FR-A4 start-up steps as the only places that catch database errors; `ComplianceRecalculation.RunDailyAsync` (like `RefreshTokenCleanup`) catches and logs them per organisation. Add the background jobs to that list in the weekly rule-change PR.

### Users
- #66 design round 1: `GET /api/users` has no test for a non-numeric page (`page=abc`) or one out of `int` range (`page=99999999999`), which model binding refuses before the validator; add both, with the field key the answer names.
- #67 design round 1: no test renames a user to the same name (also with spaces around it) with the current version, checking 200, the same `rowVersion` and no new audit row.
- #67 design round 1: no test sends a 200-character name with spaces around it, so a validator that checked the raw length would pass every test; add one, checking the stored name is the 200 characters.
- #67 design round 1: no Domain test for `AppUser.Rename`: it trims, and refuses null, empty, white space only and 201 characters.
- #67 design round 1 and round 1: no test sends a malformed `rowVersion` (`-1`, `"abc"`, `4294967296`, or a number as a string such as `"5"`), which model binding refuses before the validator; add 400 tests naming the field key, and decide whether the contract should accept a version sent as a string (it is published as `integer | string`).

### FleetAdmin
- #79 round 1: `FleetAdminTests.TwoCreatorsAtOnceWriteOneRowAndNeitherFails` would pass with the unique-violation catch deleted: the general database-error catch swallows the error too, the test does not check the log level, and nothing makes the two calls overlap; assert the Information "created by another instance" entry and no Error entry, and make the calls overlap (a held transaction or a barrier).
- #79 round 1: `AssertNoLogHolds` checks only the formatted message, not the exception passed to `LogFailed`, so the FR-A4 rule that no log holds either secret is not tested for exception text; capture `exception?.ToString()` in the test logger and check it too.
- #82 design round 1: no test has a refresh already waiting on the account row (`FOR KEY SHARE` in `RotateAsync`) while the retirement holds it; add one with the lock-wait check, asserting 401 and no unrevoked token.
- #82 round 1 (bug, not fix-now: no visitor can reach it, nothing wrong is written): `DemoSuperAdminRetirement` guards creating the context and opening the connection with a catch of every exception but cancellation, so a wiring error or a null reference would be logged as "the database could not be reached" and the API would start; narrow it to what a missing, malformed or unreachable connection string throws (`DbException`, `ArgumentException`, `InvalidOperationException`, the `FormatException` of `PostgresConnectionString`), or list the step with the health check in `docs/backend.md` (Hugo merges).
- #82 round 1: no test has an active, non-demo platform user without the Super Admin role, so dropping the role join from the "another Super Admin" check passes every test, and `u.Id != account.Id` is untested; add that case, asserting the old account stays active.

### Profile
- #84 round 1 (bug, not fix-now: emoji in a password is not normal use, and the API's 400 still shows under the field): the change-password form checks length with Naive UI's `min`/`max`, which count a surrogate pair as one character, where the API counts UTF-16 units; so 4 emoji are refused here and allowed there, and 200 pass here and are refused there. Check `value.length` in custom validators, with a test using an astral character, and keep the "same rules as the API" comment true.
- #84 round 1 (bug, not fix-now: shown only when the server fails): every error other than 400, 403 and 429 says "FleetCheck could not be reached", a 500 or 503 included, and `ProfilePage.spec.ts` asserts that wording for a 500. Say "could not be reached" only when no response came, and a general message for other statuses.
- #84 round 1: `useChangePassword` has no unit test of its own (`docs/frontend.md`, Tests: every composable), such as `saving` back to false after a failure; and no test shows that Escape and the close button close `FormDrawer`, as its comment says.

### Requests and error keys
- No NUL in request strings (found while checking #74; decided by Hugo, 2026-12-08; SPEC 7, `docs/backend.md`): `POST /api/auth/login` with the JSON escape for NUL in the email answers 500, because PostgreSQL refuses it in the lookup. One guard where requests are read refuses NUL in every string, passwords included, with 400 and the field named; the field checks of #72 stay as defence in depth. Tests: NUL sent to every string the API description lists gets 400, never 500; an architecture test for the request types the guard does not see. Design review first (authentication); the design is on draft #75, after design round 1. Parked by Hugo, 2026-12-08: a visitor cannot type NUL in the UI.
- #77 round 1: `ErrorKeyTests` checks only that each key is shaped like a camelCase path, not that it is one of the operation's published fields (`request` or `query.page` would pass), and it passes for an operation that never answers 400 (a later Super Admin route, or a route parameter other than `{id}`); assert each key is a published field of the operation, and fail when an operation with fields never answers 400 with `errors`, or narrow its comments and the one in `PublishedErrorKeys.cs`.

### Security log
- #59 round 1: no test aborts a request and checks that `ISecurityLog.RecordAsync`'s refusal row is still written (it saves with `CancellationToken.None` for that reason).
- #61 round 1: `RateLimitRefusals` reads `Stopwatch` directly, against docs/backend.md's "inject `TimeProvider`", and its sweep has no test; inject `TimeProvider` and test that a mark stays within its window and goes after two.
- #61 round 1: no cross-tenant test sends A's own access token with a sign-in refused by the validator or the rate limit; add both to `TenantIsolation/SecurityLogTenantTests`, checking the row is in `platform_security_log` with no tenant, user or `created_by`.
- #62 round 1: no test that the Super Admin's InvalidRequest and RateLimited change-password refusals go to `platform_security_log`; and `SecurityLogPasswordAndSignOutTenantTests.APasswordChangeWithBsCookieAndIdsIsRecordedOnlyInAsLog` does not assert the response status.
- #62 round 1: `ChangePassword` picks the DemoAccount reason by repeating `account.IsDemo` instead of taking it from the refusal `DemoAccountRules.EnsureMayChangePassword` throws; take the reason from the Domain refusal.
- Rate-limit mark before the save (#61 and #62 round 1): the sign-in and change-password rate limits mark the window's first refusal before its row is saved, so if that save fails no later refusal of the window is recorded; clear the mark on a failed save, with a test for each limit. (Moved from the task list by Hugo's triage, 2026-12-08: a missing log row.)

- Fix for #115's main run: `SecurityLogSignInFilterTests.EachWindowWithRefusalsGetsItsOwnRow` failed once in a full local `dotnet test` run on 2026-12-12 and passed three times alone; again on 2026-12-13, in the full run only. The test uses a 2-second window: on a busy machine the window ends before its 11 requests are sent, so none is refused. Give the test a clock it sets itself (with #61's `TimeProvider` item).

### Vehicle log
- #130 round 1, not run: an empty `?sort=` on a list endpoint may answer 500 instead of 400 (log entries, vehicles, to-dos and organisations share the pattern).
- #129 round 1: when a vehicle's use or weight changes so that it needs a CoF instead of a WoF, its open "WoF failed" to-do stays until a person closes it.

### Audit log
- #64 round 1: an entity saved with `Update` or `Attach` gets every original value equal to its current one, so the save writes no audit row (`AuditLogInterceptor` remarks); no code does this today. Add a guard (an architecture or banned-API rule against `Update`/`Attach` on audited entities), or say plainly in the remarks that such a save is not audited and name what prevents it.
- #64 round 1: `Domain/Logs/AuditLog.cs` says audit rows are written only by the audit interceptor, but nothing enforces it, and a row a feature adds by hand is detached at the start of the save without an error; add an architecture test that only `AuditLogInterceptor` constructs these types, or say in the doc that a hand-added row is dropped.

### Mock mode and live mocking
- #90 round 1 (bug, not fix-now: the list is empty and no built endpoint has such a sibling): the tests match a list entry by segment, a parameter never matching a fixed segment, but MSW at runtime lets `/api/users/:id` answer `/api/users/me` too, so a built, unlisted endpoint with a fixed segment beside a listed `{id}` endpoint would be mocked live. Fail the list check against `backend/openapi.json` when a listed parameter pattern would match a built, unlisted endpoint.
- #90 round 1: none of `main.ts`'s three start-up branches is tested (mock mode, live mocks, remove the worker); swapping them or dropping `removeMockWorker` leaves every test green. Move the choice into a small exported function and test it under each flag.
- #90 round 1: `listProblems` checks only that a whole resource's `notFinished` is not empty; an endpoint named there but missing from its `endpoints` is not caught. Require every `notFinished` entry that parses as "METHOD /path" to be in `endpoints`.
- #94 round 1: no test shows that `main.ts` uses `startLiveMocksOrContinue` (going back to `await startLiveMocks()` passes every test); with the #90 round 1 item above, test the start-up choice as one exported function.
- #95 round 1: no test covers the default time limit (`liveStartTimeoutMs`) that `main.ts` uses; test the no-argument call with fake timers. The test also switches fake timers off only on its last line; use `afterEach` or `try/finally`.
- #92 round 1 (bug, not fix-now: mock mode only, never on the live site): the mock-only Super Admin is offered change password on the profile page (`isDemo` false), and the mock's 403 shows "This is a shared demo account", which it is not. Answer it with its own message, or hide the form for it, with a test.

### Shared list components
- #98 round 1 (bug, not fix-now: only English exists and no page changes its columns): `DataTable` reads its title and detail columns for the cards once, at setup, so a change to `columns` (a locale change, a hidden column) updates the table but not the cards; make them computed.
- #100 round 1: the only test that sorts from the keyboard is in the screenshot suite, which CI does not run; add a Vitest check that the sort button takes focus and that Enter or Space on it sorts.
- #100 round 1: `OrganisationsPage.spec.ts` "one sort per click" cannot see two sorts (both calls send the same value), so removing `stopPropagation` passes; check that `update:sort` is emitted once per click.

### Organisation page
- #101 round 1: "works at 360 px: one column of fields" checks only that a field is shown; assert the column count at 360 px and from 768 px.
- #101 round 1: `useOrganisation` has no unit test (`docs/frontend.md`, Tests: every composable), and its "only the latest answer" guard is untested; add one where an earlier, slower answer arrives after a later one.

### Front-end tests
- #131's first CI run: all 543 tests passed, and the run failed on "window is not defined" from `RolePages.spec.ts`. Naive UI's message hides itself with a timer it does not clear on unmount (`MessageEnvironment.js`), so a file that ends within 3 seconds of a message can end after its window is gone. Close the open messages after each test in `shared/testing/setup.ts`.
- #96 round 1: the long-name screenshot check runs only in the local screenshot suite, not in CI, and drives "Mock Super Admin", which overflowed the base by only about 15 to 20 px; drive a name that clearly cannot fit and assert the ellipsis (`scrollWidth > clientWidth` on the name).
- #98 round 1: `dates.spec.ts` says "the same day whatever the browser time zone" but never sets one, so dropping `timeZone: 'UTC'` from `formatDate` passes in UTC and in UTC+13; run the case in a zone west of UTC.
- #98 round 1: no test shows the sample-data banner hidden when none of the page's endpoints is listed (`shown` always true passes every test); add a component test with an unlisted endpoint.
- `AdminLayout.spec.ts`, "names each entry in a tooltip while collapsed": took 1.7 s against `vi.waitFor`'s 1 s default once, in a full run right after the back-end tests (seen while checking #97), and passed on every rerun; like the `navigation.spec.ts` item below, find why it is slow then rather than raise the timeout.
- `frontend/src/app/tests/navigation.spec.ts`, "a visitor opening a page signs in and lands on that page": its `vi.waitFor` timed out once in a full run right after the back-end tests (seen while checking #54), and passed on every rerun. Find why it is slow under load; do not raise the timeout without a reason.
- #77 round 1: `LoginPage.spec.ts` (line 194) and `useForm.spec.ts` (lines 29, 41, 56) still give server errors under the old PascalCase keys (`Email`, `Organisation`, `Other`), passing only because `useForm` matches keys without case; use the published camelCase keys.

### Vehicles
- #111 round 1: `VehicleWriteTests.TwoReadingsAtOnceAreBothCheckedAgainstTheLatest` passes without the `FOR UPDATE` lock in `VehicleUpdates.AddReadingAsync` (both requests then see no latest reading, and the test accepts two 201s); make the race deterministic (hold the vehicle row lock from the test while both requests start) and assert a lower reading never lands after a higher one.
- #111 round 1: a reading lower than the latest is refused with 400 but not logged, as FR-V3a and `docs/core-rules.md` (Telematics) ask; log the refusal with the vehicle ID and both readings, with a test of the line.

### Comment and doc wording (docs and comments only)
- #55 round 1: the #54 entry in `docs/agent-log.md` gives "the agent now runs the checks from the worktree it pushes from" as its guard, which is a promise, not a test, rule or `CLAUDE.md` line; say that no guard was added, or propose a `CLAUDE.md` line.
- #58 round 1: `SigningKeyTests` says a process still running after a minute "has started", but nothing checks that it started; say "did not exit within a minute".
- #59 round 1: the comments on the log tables' user columns (`Domain/Logs/SecurityLog.cs`, `SecurityLogConfigurations.cs`) cite "docs/database.md, the user on a log row", which `main` did not have when they were reviewed (#60 added it afterwards); check the citation matches the merged exception's wording.
- #59 round 1: `Login.cs` and `SecurityLogSignInTests` say every sign-in refusal writes a row, which holds only once the filter's refusals are recorded (PR B of the security log); say which refusals each records.
- #69 round 1: `DemoAccountRules.EnsureOrganisationMayChange` (and the class summary) says only the Super Admin may change a shared account "through its own platform path, which does not call this rule", but no platform path exists and `AppUser.Rename` calls the rule unconditionally; say what the code does today.
- #69 round 2: the XML doc on `UserUpdateTests.AnOrgAdminCannotRenameASharedAccount` says the email sent is ignored, but the test sees only refused (403) requests, where nothing is saved; say what it shows (the email guard is in `ASharedOrgAdminMayStillRenameANonSharedUser`).
- #77 round 1: `useForm.ts` (line 7) says keys are matched without case "since the API names them as its C# properties"; since #77 the API publishes camelCase keys. Update the reason, or drop the case-insensitive match.
- #77 round 1: the XML doc on `CamelCaseQueryParameters` says "the validation error keys stay as they are"; since #77 they are `page` and `pageSize`.
- #77 round 1: `mvc.ImplementationType!` in `PublishedErrorKeys.cs` and two `GetString()!` in `ApiOperations.cs` use the null-forgiving operator with no comment saying why the value cannot be null (`docs/backend.md`, Nullability).
- #79 round 1: the comment on the deploy step "Check the FleetAdmin secrets" (`.github/workflows/main.yml`) says it does the same checks as `FleetAdminOptions.Validator`, but it counts the email in code points, not UTF-16 units, and Python's white space and lower-casing differ from .NET's for a few characters; count in UTF-16 units, or say "the same checks for ordinary values" (Hugo merges: workflow).
- #83 round 1: the #82 entry in `docs/agent-log.md` says "one condition" of the "another Super Admin" check has no test, where #82 round 1 named two (the role join and `u.Id != account.Id`), and leaves out the design-round slips (race tests that did not wait on the lock, the wrong row-version claim) and the iterations line for the mock-only Super Admin that #82 did not write.
- #86 design round 1: SPEC 7.2 lists no `page`/`pageSize` and no order for the Org Admin's `GET /api/subscription/history` and `/payments`, where the platform versions have both (newest first) and `docs/backend.md` pages every list; add them (Hugo merges: SPEC).
- #84 round 1: `ChangePasswordDrawer.vue` says "no password stays in the page after it closes", but the fields are emptied only when it opens again; empty them on close (and after a change), or say it starts empty each time it opens.
- #87 round 1: the #86 entry in `docs/agent-log.md` leaves out two doc slips (round 1: no paging or order on the Org Admin's `/api/subscription/history` and `/payments`; round 2: 7180d12 made every `/status` change revoke the refresh tokens, fixed in ca42f59), and its "Fix:" line says every round 1 should-fix is on a task line, where the paging wording is on this list.
- #88 design round 2: SPEC 6.3 (No stale entry) says "when an API task builds an endpoint, the test fails until the list is updated", which does not hold for a resource listed whole: its endpoints are already listed, and only its API task takes it off (Hugo merges: SPEC). Limit the sentence to endpoints not listed whole, or have the test fail once every endpoint the "not finished" entry still names is in `backend/openapi.json`.
- #89 round 1: the #88 entry in `docs/agent-log.md` says "Hugo agreed to fold round 1's should-fixes in", where only the wording and test-rule ones were folded in (the problem `type` placement was not); say so.
- #92 round 1: `menu.spec.ts` (line 10) and `AdminLayout.spec.ts` (line 24) still call `mockSuperAdmin` "FleetAdmin"; it is the mock-only Super Admin of SPEC 6.3. `ProfilePage.spec.ts` (line 295) says "every mock account is shared", no longer true. `setup.ts` (line 19) names `liveBuild.spec.ts` only; the bundle test (`liveBundle.spec.ts`) runs in the node environment too.
- #93 round 1: the #91 entry in `docs/agent-log.md` leaves out the `provisional` slip (SPEC 7.2 against FR-C6) and its "Fix:" line does not say where that bug was placed; and the #89 to #92 entries are not newest first (they should run #91, #90, #92, #89).
- #95 round 1: `startLiveMocksOrContinue`'s comment says the listed calls then reach the server, but the time limit only stops the wait: a worker that activates after it starts answering mid-session. Say so, or ignore a start that finishes after the limit.
- #99 round 1: in `docs/agent-log.md`, the "Live mock start guard" entry covers #94 and #95 where each PR gets its own entry; and the #93 entry's "Fix:" says "this PR" for the move #99 made.
- #79 round 1: `CLAUDE.md` (Tenant isolation) lists "the start-up check that no organisation user has FleetAdmin's email" as a `PlatformQuery` use, but `FleetAdminCreator` checks each organisation inside `TenantScope.For` instead; propose dropping that parenthetical (Hugo changes `CLAUDE.md`).
