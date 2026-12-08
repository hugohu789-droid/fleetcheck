# Iterations

Full plan: `SPEC.md` section 13. Mark tasks done only when they meet the definition of done in `CLAUDE.md`.

## Current: I1 Sign-in, roles and tenant isolation

Exit check: each role signs in on the live site and sees its own menu; the isolation tests pass in CI.

One line is one task. A task with more than one behaviour that could be reviewed on its own is split into several pull requests (`CLAUDE.md`, How to work on a task, step 2), and its line is ticked when the last one merges. The agent merges a PR once CI is green and the reviewer reports no must-fix. "Hugo merges" marks a PR that Hugo still merges (`CLAUDE.md`, Merging), so the agent stops there.

Done
- [x] Back-end coding standards: `docs/backend.md` (endpoints, routes and status codes, paged lists, DTOs mapped by hand, one handler per use case, async and data access, typed business exceptions, logging, options, nullability), linked from `CLAUDE.md`; fallback authorization policy; `BannedApiAnalyzers` with `BannedSymbols.txt`, CA2254 as an error; architecture tests for the fallback policy, no entities in responses and no public setters on Domain entities. Hugo merges (`CLAUDE.md`, new package, authorization)
- [x] Database conventions and the migration pipeline: `snake_case` names, UUID keys, audit columns, row version; first migration (`tenant`); migration bundle run against Neon in `main.yml` before deploy. Hugo merges (migration)
- [x] Tenant isolation core, SPEC 7.1 rules 1, 2 and 7: `ICurrentTenant` from the token, `ITenantOwned` with the global query filter, `TenantId` set on save, a tenant-owned query with no tenant throws, `PlatformQuery`, other tenant's record is 404; architecture test that no DTO has `TenantId`. Hugo merges (tenant isolation)
- [x] Users, roles and permissions: tables (`app_user`, `role`, `permission`, `role_permission`, `user_role`, and `platform_user` and `platform_user_role` for the Super Admin, who belongs to no organisation), the three system roles and the full permission catalogue from SPEC 3.3 seeded by migration; one authorization policy per permission code. No `menu` table in the demo release: the menu is defined in front-end code (SPEC 3.2; database-driven menus come in Release 3). Hugo merges (permissions, migration)
- [x] Login and access token (FR-A1, FR-A2): `POST /api/auth/login` with ASP.NET Core Identity's password hasher, 15-minute JWT, `GET /api/auth/me` returning the user and their permissions. Needs the `JWT_SIGNING_KEY` GitHub secret (passed to Container Apps as a secret); the agent tells Hugo before this PR is merged. Hugo merges (secrets and infrastructure)
- [x] Refresh token and logout (FR-A2, FR-A3): `refresh_token` (organisation users, tenant-owned) and `platform_refresh_token` (Super Admin) tables storing only a hash of each token, found by hash through `SignInLookup` (SPEC 7.1 rule 2); 7-day token in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie with path `/api/auth`; rotation on `POST /api/auth/refresh`; reuse detection: a revoked token presented again revokes the user's whole token family; `POST /api/auth/logout` revokes the token. Refresh is refused for a disabled account, and that attempt revokes all the account's refresh tokens (reviewer note on #26: a disabled user otherwise keeps policy-protected access until the 15-minute access token expires). Revoking on disable comes with the disable operation (FR-U1, noted below).
- [x] Absolute session lifetime (FR-A2): each token family records when its first sign-in happened; a refresh more than 30 days after that returns 401 and does not rotate. Applies to organisation users and the Super Admin.
- [x] Refresh token cleanup (FR-A2): a daily hosted job deletes refresh token rows 30 days after they expire or are revoked, for each organisation inside `TenantScope.For` that organisation, then the platform rows with no scope; tested so that a run for one organisation leaves the others' rows alone (SPEC 7.1 rule 4).
- [x] Forwarded headers: the API takes the client IP and scheme from `X-Forwarded-*` only when the request comes from our own proxy (Nginx and the Container Apps ingress); a client-supplied `X-Forwarded-For` is not trusted. Needed for the security log and the login rate limit, which comes after it. Hugo merges if it changes the Nginx or infrastructure config
- [x] Front-end coding standards: `docs/frontend.md` (list pages, page states, forms, data fetching, dates, statuses, accessibility, tests), linked from `CLAUDE.md`; ESLint rules for what a tool can check (`no-explicit-any`, `vue/no-v-html`, axios only in `shared/api`, no imports of another module's internals, no `localStorage` or `sessionStorage`, `eslint-plugin-vuejs-accessibility`). Hugo merges (`CLAUDE.md`, new package)

Next, in this order, so a visitor can sign in on the live site as soon as possible: demo accounts and demo mode off by default, then the front end needed to sign in, then the README "Try it" section, then the remaining back-end tasks, then the profile page and the exit check.
- [x] Demo organisations and accounts (FR-A4): organisations A and B with an Org Admin and an Org User each, and a Super Admin. Fixed, public user names and password in the seed data, marked demo-only; each account flagged `is_demo`. Demo accounts cannot change their password, and cannot delete organisations or users (Super Admin included): enforced in Domain, so the delete endpoints added later inherit it. `GET /api/auth/demo-accounts` lists the five accounts when demo mode is on.
- [x] Demo mode off by default: `Demo:Enabled` false in `appsettings.json`, true in `compose.yaml` and in the API's Container Apps settings in `infra/main.bicep`, so a deployment that is not the demo never seeds public accounts (reviewer should-fix on #37). Hugo merges (infrastructure)
- [x] Login page, auth store and HTTP client (SPEC 6.3, FR-A4): `BlankLayout`, access token in memory only, refresh on a 401 once with queued requests, logout in the header; MSW handlers for every auth endpoint. The login page lists the five demo accounts from `GET /api/auth/demo-accounts` with one-click sign-in, the Org Admin of organisation A pre-selected (SPEC 2.2 starts there), and a short note that the demo may take up to 20 seconds to wake up.
- [x] Menu, routes and permissions: the menu per role from SPEC 3.3 defined in code and filtered by the user's permissions; route guard (signed in and permission, otherwise `/403`); `v-permission`; a "Coming soon" page for menu entries whose feature is not built yet; a not-found page.
- [x] README "Try it": a section at the top with the live URL, the five demo accounts and their password, and the wake-up note.

Design system (`docs/design-system.md`, section 9), in this order, before the remaining tasks below. Build only what the file marks "now". Every front-end PR description has the screenshots `docs/design-system.md` section 8 asks for.
- [x] Rules PR: `docs/design-system.md`, linked from `CLAUDE.md` and `docs/frontend.md`; the sidebar breakpoint change noted in `frontend.md`. Hugo merges (rules)
- [x] `organisationName` (null for the Super Admin) and `isDemo` on `GET /api/auth/me`, with tests and regenerated API types.
- [x] Theme and type: overrides and extra tokens in `src/app/theme.ts`, CSS custom properties, fonts, the `.num` class, contrast test; Playwright for the screenshots. Hugo merges (new packages: `@fontsource-variable/inter`, `@fontsource/jetbrains-mono`, `@playwright/test`)
- [x] Layout and menu: groups and icons in `menu.ts`, collapsible sidebar with the context pill, breakpoint at 1024 px, header in the design system's order, theme menu, user menu with Profile and Sign out, `PageHeader`, `EmptyState`, restyled `ComingSoonPage`. Hugo merges (new package: `lucide-vue-next`)
- [x] Sign-in page: two-column layout, brand panel, demo accounts grouped by organisation.

Then the remaining I1 tasks:
- [x] Login rate limit (FR-A1): the built-in ASP.NET Core rate limiter on `POST /api/auth/login`: 10 attempts a minute per client IP and email, 30 a minute per client IP (fixed windows); over the limit returns 429 with problem details and `Retry-After`. Needs the forwarded-headers task first, so the IP is the real client's and not the proxy's.
- [x] Change password (FR-A3): `POST /api/auth/change-password`; refused for demo accounts (their password is public); the checks in SPEC's order, the per-account rate limit, and the other sessions signed out in the same transaction. Tests include the order: a request with an invalid new password gets 400 naming only the new-password field, the same whether the current password sent is right or wrong, and a demo account with a valid new password and a wrong current password gets 403.
- [x] Security log (FR-L2): `security_log` (tenant-owned) and `platform_security_log` (no organisation), append-only; the events SPEC FR-L2 lists for now (sign-in succeeded and refused, sign-out, password changed and refused, rate-limit refusals included), with the reason, the real client IP and user agent; one row per rate-limit key and window; cross-tenant tests; no screen.
- [x] Audit log interceptor (FR-L1): `audit_log`, an EF Core `SaveChanges` interceptor recording who, when, entity and changed fields with old and new values; password and token hashes never recorded; no screen.
- [x] View and edit users in the own organisation (FR-U1, FR-U2, partly): `GET /api/users`, `GET /api/users/{id}`, `PUT /api/users/{id}` (name) for the Org Admin; with the tenant isolation acceptance tests, SPEC 7.1 rules 1, 3 and 7: organisation A reads and updates organisation B's user with B's ID and gets 404, and B's row is unchanged; tests in `Integration.Tests/TenantIsolation`.

Then, in this order (plan change by Hugo, 2026-12-07: shared accounts, FleetAdmin, organisations, subscriptions and payments in I1, mock first; SPEC FR-A4, FR-T1 to FR-T5, FR-U1, FR-U3, 6.3):
- [x] Shared accounts cannot be renamed by an Org Admin (FR-A4): `PUT /api/users/{id}` (#67) refuses an Org Admin's change to a shared account (today `is_demo`) with 403 and leaves the name unchanged, with a test. First, because #67 is live.

Then the bugs found in review (triage by Hugo, 2026-12-07; `CLAUDE.md`, How to work on a task, step 9), one small PR each, in this order, before any API contract for the mock screens is written:
- [x] Query parameter names (#66 round 1): `GET /api/users` publishes its query parameters as `Page` and `PageSize`, where `docs/backend.md` and `docs/frontend.md` say `page` and `pageSize`; bind them under the lower-case names, with a test, and regenerate `openapi.json` and `schema.d.ts`.
- [x] Names PostgreSQL refuses (#67 design round 1): `displayName` accepts a NUL character and unpaired surrogates, which PostgreSQL refuses, so the rename answers 500, not 400; refuse control characters (at least NUL) and unpaired surrogates in the validator and in `UserFields.DisplayName`, with a 400 test for each.
- [x] Request-check refusals with 415 (#61 and #62 round 1): `RequestChecks.Refused` counts only a short-circuited 400, so a sign-in or change-password request with a missing or wrong Content-Type (415) uses a rate-limit permit and writes no security log row, though the remarks say the request checks' refusals are recorded; record it as InvalidRequest (or say that only 400s are request checks), with a test sending a non-JSON content type to each endpoint.
- [x] Validation error keys (decided by Hugo, 2026-12-08; SPEC 7, `docs/backend.md`): error keys are the C# property (`DisplayName`, `Page`) when the validator refuses a field and the JSON path (`$.displayName`) when the JSON reader does, where the rule docs now say the camelCase field path as published (`displayName`, `address.city`, `items[0].name`), the same either way. One place in Api sets the keys for every endpoint, with a test that fails if any error key is not camelCase or starts with `$.`; update the tests that expect the old keys. (#77)

Then, in this order (plan change by Hugo, 2026-12-08: features first, so the live site shows a working system soon; bugs are triaged by `CLAUDE.md`, Bug triage, and the rest wait on "Known issues (not fixed yet)" below):
- [ ] FleetAdmin from secrets and removing the public Super Admin (FR-A4): FleetAdmin created at start-up from two new secrets (email and initial password) when no platform user has that email; then a one-off step disables the old public Super Admin and revokes its refresh tokens (no delete), and it is removed from the seed, `GET /api/auth/demo-accounts`, the sign-in page and the README. On the live site FleetAdmin exists before the old Super Admin is disabled. Hugo merges (secrets and infrastructure; a step that updates rows)
  - Design: #79 (design round 1, no must-fix). Three PRs, in this order, each merged by Hugo: a rules PR (the SPEC FR-A4 answers and `docs/design-system.md`); PR A, FleetAdmin from secrets (#79); PR B, removing the old Super Admin, after Hugo has signed in as FleetAdmin on the live site.
  - SPEC gaps settled by Hugo, 2026-12-08, in SPEC FR-A4: missing or bad secrets; two instances starting together; a changed email secret; the error log without the email; the shared-account domain refused for FleetAdmin. `docs/design-system.md` updated with FR-A4. "Must change password" for FleetAdmin moves to the organisation management task.
- [ ] Profile page with change password (FR-A3; not offered to shared accounts). Hugo changes FleetAdmin's initial password here.
- [ ] Mock screens for every main page (SPEC 6.3): organisations, users, subscriptions, payments, the vehicles list and detail, the Org Admin dashboard and to-dos. Their API contracts written in SPEC first (rules PR, Hugo merges); the screens on MSW mocks with temporary types; on the live site only the endpoints not built yet are mocked, and pages using them show the sample-data banner.
  - SPEC gap to settle in its rules PR, which is its design (#68 design round 1): SPEC 6.3's live mocking does not say how the live handler set is chosen, that built and auth endpoints are never mocked live, that unhandled requests go to the server, or how the service worker is removed when the last mock goes; add these, with a test that the live build mocks only the listed endpoints.
- [ ] Organisation management API (FR-T1, FR-T5 without vehicle classes): create, edit, suspend, cancel and reactivate, with the readable code; the first Org Admin with a temporary password and "must change password", and that check on every endpoint (FR-A1); the first subscription with the defaults; the sign-in and refresh refusals for a suspended or cancelled organisation and an ended subscription (FR-A1, FR-A2, FR-T4); then connect its screens. Design review first (security).
  - SPEC gaps to settle in its design review (#68 design rounds 1 and 2):
    - FR-A1's "must change password" rule does not say whether the SignalR hub (`/api/hubs/fleet`) is refused too, or what guard covers endpoints added later; name the hub, and a global filter with a test listing the exempt endpoints.
    - FR-L2's events do not list a password reset by an admin, a user disabled, an organisation suspended or cancelled, or a must-change refusal; and the FR-T1 note gives one reason, "organisation suspended", where FR-L2 now has cancelled and subscription ended too.
    - Temporary passwords (FR-U1, FR-T5) have no lifetime; consider one (for example 7 days).
    - Whether FleetAdmin gets "must change password" (FR-A1): it exists before the mark does, and start-up never changes an existing platform user (SPEC FR-A4; moved from the FleetAdmin task, #79).
    - The "platform-only permission" in SPEC 7.1 rule 1's exception and `CLAUDE.md` is not tied to a guard; add an architecture test that every action under `/api/platform/organisations/{organisationId}` has a policy from the platform-only set (or a SPEC rule that platform permissions are only in platform-scope roles).
    - `docs/backend.md` says routes are `/api/<plural-resource>`; add the platform form `/api/platform/organisations/{organisationId}/...` (Hugo merges: rule doc).
- [ ] User management API (FR-U1, FR-U3, the shared-account rules of FR-A4): create within the user limit, with the organisation row locked (design review first: concurrency); edit; disable, revoking the user's refresh tokens; roles; reset password with "must change password"; the new user attributes; `is_demo` renamed to `is_shared` (expand then contract); the shared Org Admin's emails limited to the test domain; the Super Admin's platform endpoints for shared accounts (`org_user:manage`, SPEC 7.1 rule 1, exception); then connect its screens. `UserReadTests` keeps reading its expected users at test time, so its paging tests do not depend on the users later tests add (#66 design round 1).
  - SPEC gaps to settle in its design review (#68 design rounds 1 and 2):
    - FR-A4 renames only `app_user.is_demo`; say what happens to `platform_user.is_demo` and to the old delete rule (`DemoDeleteInterceptor`, `EnsureMayDelete`).
    - FR-U3 locks the organisation row only when a user is created; say whether re-enabling a disabled user exists (it would take a place too, with the same lock) and what happens when the limit is lowered below the active count.
    - SPEC does not say what a platform endpoint with `org_user:manage` does when pointed at a non-shared user; say it is 404 (or allowed on purpose), with a test.
- [ ] Subscription and payment APIs (FR-T2 to FR-T4): the subscription and its append-only history, the seeded open-ended subscriptions of the test organisations, payments and refunds (the refunds of a payment never more than the payment; design review first: concurrency), read-only for the Org Admin; then connect their screens.
  - SPEC gaps to settle in its design review (#68 design round 1): SPEC 8.3 still lists "subscription plans" as a table, and the Super Admin dashboard (FR-D) says "subscriptions expiring" where 3.3 now says "ending"; align the wording. FR-T2's auto-renew has no behaviour and the vehicle limit is enforced nowhere; define both or mark them as stored only.
- [ ] Renewal token feature: its rules PR first (Hugo merges), written from the decisions agreed in the comment on #68 (https://github.com/hugohu789-droid/fleetcheck/pull/68#issuecomment-7477735532); then the feature. Design review first (security).
- [ ] Known issues fix pass: one PR per area of "Known issues (not fixed yet)" below, each item fixed or, where the fix is no longer wanted, removed with a reason.
- [ ] README and docs: sign-in, shared accounts, roles; exit check on the live site for each role; decide whether to remove the test organisations.

## Known issues (not fixed yet)

Logged, not fixed yet (`CLAUDE.md`, Bug triage and How to work on a task, step 9): bugs a visitor cannot hit by using the UI normally, missing tests and wording, grouped by area. No PR fixes them until the feature tasks above are done; then one fix pass per area, one area per PR, before the README and the exit check.

### Users
- #66 design round 1: `GET /api/users` has no test for a non-numeric page (`page=abc`) or one out of `int` range (`page=99999999999`), which model binding refuses before the validator; add both, with the field key the answer names.
- #67 design round 1: no test renames a user to the same name (also with spaces around it) with the current version, checking 200, the same `rowVersion` and no new audit row.
- #67 design round 1: no test sends a 200-character name with spaces around it, so a validator that checked the raw length would pass every test; add one, checking the stored name is the 200 characters.
- #67 design round 1: no Domain test for `AppUser.Rename`: it trims, and refuses null, empty, white space only and 201 characters.
- #67 design round 1 and round 1: no test sends a malformed `rowVersion` (`-1`, `"abc"`, `4294967296`, or a number as a string such as `"5"`), which model binding refuses before the validator; add 400 tests naming the field key, and decide whether the contract should accept a version sent as a string (it is published as `integer | string`).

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

### Audit log
- #64 round 1: an entity saved with `Update` or `Attach` gets every original value equal to its current one, so the save writes no audit row (`AuditLogInterceptor` remarks); no code does this today. Add a guard (an architecture or banned-API rule against `Update`/`Attach` on audited entities), or say plainly in the remarks that such a save is not audited and name what prevents it.
- #64 round 1: `Domain/Logs/AuditLog.cs` says audit rows are written only by the audit interceptor, but nothing enforces it, and a row a feature adds by hand is detached at the start of the save without an error; add an architecture test that only `AuditLogInterceptor` constructs these types, or say in the doc that a hand-added row is dropped.

### Front-end tests
- `frontend/src/app/tests/navigation.spec.ts`, "a visitor opening a page signs in and lands on that page": its `vi.waitFor` timed out once in a full run right after the back-end tests (seen while checking #54), and passed on every rerun. Find why it is slow under load; do not raise the timeout without a reason.
- #77 round 1: `LoginPage.spec.ts` (line 194) and `useForm.spec.ts` (lines 29, 41, 56) still give server errors under the old PascalCase keys (`Email`, `Organisation`, `Other`), passing only because `useForm` matches keys without case; use the published camelCase keys.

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

## Review rounds per PR

Every round of the `reviewer` on the code, the last clean one included (design-review rounds after a `+`), so we can see whether the process in `CLAUDE.md` (How to work on a task) converges. The counts before this process are from the round numbers in the PR comments. The author appends each PR in the next PR after it merges (step 11).

Rounds: #48 6, #51 9, #52 7, #53 3, #54 3, #58 1, #55 2, #59 1+2, #61 1, #62 1, #64 1+2, #66 1+2, #67 1+1, #68 0+2, #69 2+1, #71 1, #72 1, #74 1+2, #77 1

## Open questions

- #64 round 1 note: reference rows the migrations seed with `HasData` (roles, permissions, grants) get no audit row, while the demo seeder's rows get one with no user. SPEC FR-L1 mentions seed data with no user. Is migration-seeded reference data meant to stay unaudited? (Asked 2026-12-07.)
- #59 round 1: the security log's user agent departs from SPEC FR-L2's "as sent, cut to 512 characters": every control character is removed, not only NUL, and the 512 counts UTF-16 units. Propose SPEC wording for what is stored, or clean only what PostgreSQL refuses? (Moved here from the follow-ups, 2026-12-07.)

## Noted for later iterations

- I11: the default page size of `GET /api/users` is the constant `ListUsersRequest.DefaultPageSize` (20) until SPEC 8.3's "default page size" system parameter exists; replace it then (#66 design round 1 note).
- FR-T1, suspended organisations, now in I1's organisation management task, where the same checks also cover a cancelled organisation and an ended subscription (decided by Hugo, 2026-12-06; SPEC FR-A1, FR-A2, FR-T1, FR-L2): the sign-in check (403 only after the right password), the refresh check (401, revoking all the user's refresh tokens) and the revocation of all the organisation's users' refresh tokens on suspend (same transaction) come with FR-T1, each with tests. These include a test showing that a wrong password for a suspended organisation's user gets the same answer as for an active organisation's user. The sign-in page shows the 403 message. The security log records the sign-in and refresh refusals with the reason "organisation suspended".
- FR-L6, log retention job: deletes audit and security log rows after 1 year and integration log rows after 90 days (system parameters), per organisation in its tenant scope, then `platform_security_log` with no tenant scope (`docs/database.md`). Not in I1.
- FR-U1, when disabling a user is built: disabling an account revokes all its refresh tokens in the same transaction (decided for the refresh token task).
- `family_started_at` on `refresh_token` and `platform_refresh_token` is nullable only for the deploy that added it (expand first). A later migration fills any nulls with the family's earliest start (not each token's own issue time, which is later for a rotated token) and makes it NOT NULL (contract), once no version that leaves it empty is running.
- FR-A4, shared accounts (Hugo, 2026-12-07): the shared-account rules in SPEC FR-A4 replace the demo lock-out rule of #38. They are built with the user management task, in Domain (`DemoAccountRules`, renamed with `is_shared`), applied where every such change passes, with a test for each action.
- I3: the Vehicle classes and Compliance rules screens come with the compliance engine, so their Coming soon pages say I3. SPEC 13 places neither screen; Hugo decided this on 2026-12-05, in the layout and menu task (#48).
- FR-L2, when the security log is built: a sign-in attempt refused by the rate limit never reaches the Login use case, so `LoginRateLimitFilter` records it (decided for the login rate limit task, #50). The same holds for a change-password attempt refused by its rate limit: `ChangePasswordRateLimitFilter` records it. Refused change attempts are recorded too (Hugo, 2026-12-06; SPEC FR-L2).
- Sign-out (FR-A3, FR-L2): the refresh token's revocation and the SignedOut row are saved separately, so if the row's save fails after the revocation the client gets 500 and the refresh cookie is not deleted, though the session has ended. Accepted as is (Hugo, 2026-12-07, #62 round 1 note).

## Done: I0 Walking skeleton

Exit check: the empty app is live at a public URL and CI is green.

- [x] Repository with `SPEC.md`, `CLAUDE.md`, `docs/agent-log.md`, `.gitignore`, `.editorconfig`
- [x] .NET solution with Domain, Application, Infrastructure, Api projects and the three test projects
- [x] Architecture tests: layer references; no `DbContext` in controllers; no `IgnoreQueryFilters` outside `PlatformQuery`; no system clock in Domain
- [x] `GET /api/health` returning version and database status
- [x] Vue 3 + Vite + TypeScript app with Naive UI, router, Pinia, vue-i18n, layout with sidebar, light and dark theme
- [x] Mock mode with MSW (`npm run dev:mock`) and a "Mock data" badge
- [x] Home page that calls `/api/health`
- [x] Nginx image: static files, SPA fallback, `/api` and `/api/hubs` proxy, security headers
- [x] Docker Compose: postgres, api, nginx
- [x] GitHub Actions on pull requests: lint, type check, unit and architecture tests, build both images
- [x] GitHub Actions on main: push images to ghcr.io, deploy to Azure Container Apps (OIDC), Neon connection from secrets
- [x] README: what this is, how to run it, live URL
