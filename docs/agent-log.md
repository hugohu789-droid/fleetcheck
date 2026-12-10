# Agent log

Mistakes made by AI coding agents that were caught, how they were caught, and the guard added so they cannot come back. Format is described in `docs/process.md` (Agent log). Only the latest 20 entries are kept here.

<!-- Newest entry first. -->

## 2026-12-09 Organisation page: a layout change beyond the task, a meaning SPEC did not give, and two loose tests
- What happened, in PR [#101](https://github.com/hugohu789-droid/fleetcheck/pull/101) (squashed as 6d04a62): to get a three-crumb breadcrumb past the 360 px overflow check, the header left the breadcrumb out on every phone page, against `docs/design-system.md` 4.1; the `postalAddress` type comment and the page gave a null postal address a meaning SPEC 7.2 did not state; the 360 px test does not check the column count, and `useOrganisation`'s latest-answer guard has no test.
- How it was caught: review round 1 on #101 (should-fix: bug as work beyond the task, SPEC gap, missing test).
- Fix: commit 8688fc9 on #101 (the breadcrumb's items shrink instead); the meaning settled by Hugo and written in SPEC 7.2 by #102; the tests are under "Known issues (not fixed yet)".
- Guard added: none new. Proposed `CLAUDE.md` line (Front-end rules): "A layout fix for one page changes only that page, or is a design-system change proposed first."

## 2026-12-09 Keyboard sort: tests that CI does not run or cannot see the fault
- What happened, in PR [#100](https://github.com/hugohu789-droid/fleetcheck/pull/100) (squashed as 6e5d319): the keyboard test is only in the screenshot suite, which CI does not run, and the click test cannot tell one sort from two.
- How it was caught: review round 1 on #100 (should-fix: missing test).
- Fix: logged under "Known issues (not fixed yet)" in `docs/iterations.md`.
- Guard added: none.

## 2026-12-09 #93 to #98 bookkeeping: an entry for two PRs, an item in the wrong area
- What happened, in PR [#99](https://github.com/hugohu789-droid/fleetcheck/pull/99) (squashed as 9b8fcce): one agent-log entry covers #94 and #95; the #98 cards-columns bug was filed under "Front-end tests" rather than its own area; the #93 entry says "this PR" for a move #99 made.
- How it was caught: review round 1 on #99 (should-fix: wording).
- Fix: the #99 to #101 bookkeeping PR moves the cards-columns item to "Shared list components"; the entry wording is under "Known issues (not fixed yet)".
- Guard added: none.

## 2026-12-09 Organisations list: mouse-only sorting, and tests that would not catch two breaks
- What happened, in PR [#98](https://github.com/hugohu789-droid/fleetcheck/pull/98) (squashed as fec250c): the shared `DataTable` sorts through Naive UI's header cells, which only take a click, so a keyboard user cannot sort; its cards read their columns once, at setup; `dates.spec.ts` claims a time-zone check it never sets up; no test shows the sample-data banner hidden for an unlisted endpoint.
- How it was caught: review round 1 on #98 (should-fix: bug, missing test).
- Fix: the keyboard sort is a fix-now task right after the mock screens line in `docs/iterations.md`; the rest is under "Known issues (not fixed yet)".
- Guard added: none yet; the fix task adds a keyboard test for the shared table.

## 2026-12-09 Header long-name fix: a screenshot helper that raced the login page's prefill
- What happened, in PR [#96](https://github.com/hugohu789-droid/fleetcheck/pull/96) (squashed as d83b012): the new `signInAsSuperAdmin` typed before the login page's demo-account prefill had run, so about one run in 40 the two addresses ran together and sign-in timed out; and its long-name check drives a name only just too long, and runs only in the local screenshot suite.
- How it was caught: the race by running the screenshot suite for #98 (the failure's page snapshot showed both addresses in the email box); the weak check by review round 1 on #96 (should-fix: missing test).
- Fix: the helper waits for the demo accounts, [#97](https://github.com/hugohu789-droid/fleetcheck/pull/97) (squashed as 682ff32); the weak check is under "Known issues (not fixed yet)".
- Guard added: none new; the other sign-in tests already waited for the demo accounts, and the helper now does too.

## 2026-12-09 Live mock start guard: a start that never finishes, and an untested default
- What happened, in PR [#94](https://github.com/hugohu789-droid/fleetcheck/pull/94) (squashed as 037839b): the guard caught a start that fails but not one that never settles (MSW waits without a limit for the worker), so the app could still fail to mount; no test shows `main.ts` uses the guard. In PR [#95](https://github.com/hugohu789-droid/fleetcheck/pull/95) (squashed as b95cca6), which added the time limit: its comment says calls then go to the server, though a late activation still takes effect, and the default limit `main.ts` uses has no test.
- How it was caught: review round 1 on #94 and on #95 (should-fix: bug, missing test, wording).
- Fix: the never-finishing start in #95; the rest is under "Known issues (not fixed yet)".
- Guard added: `liveMocks.spec.ts`, a start that never resolves still lets the call resolve once the limit passes.

## 2026-12-09 #89 to #92 bookkeeping: a bug placed where it would be fixed too late
- What happened, in PR [#93](https://github.com/hugohu789-droid/fleetcheck/pull/93) (squashed as 78a56cc): the #91 design round 1 `provisional` bug went on the known-issues list ("no screen is built on it yet"), though part 2 of the current task builds the vehicle detail screen on it; the #91 agent-log entry leaves that slip out; the four new entries are not newest first.
- How it was caught: review round 1 on #93 (should-fix: bug, wording).
- Fix: this PR moves the `provisional` bug to the mock screens line, to settle before the vehicle detail screen; the wording is under "Known issues (not fixed yet)".
- Guard added: none. Proposed `CLAUDE.md` line (How to work on a task, step 9): "Before logging a bug as not fix-now, check that no task before the fix pass builds on it."

## 2026-12-09 Mock-only Super Admin: a wrong refusal message and comments left naming the old account
- What happened, in PR [#92](https://github.com/hugohu789-droid/fleetcheck/pull/92) (squashed as 9c200b2): the mock-only Super Admin is not a shared account, so the profile page offers it change password, and the mock's 403 then shows the shared-account message; test comments in `menu.spec.ts`, `AdminLayout.spec.ts` and `ProfilePage.spec.ts` still describe the old password-less FleetAdmin or "every mock account is shared", and `setup.ts` names one of the two node-environment tests.
- How it was caught: review round 1 on #92 (should-fix: bug, wording).
- Fix: logged under "Known issues (not fixed yet)" in `docs/iterations.md`.
- Guard added: none new. Earlier proposed line (#77): "When a change alters behaviour, search comments, docs and test fixtures for the old behaviour."

## 2026-12-09 Part 2 contracts: permission scope left open for the Org User
- What happened, in PR [#91](https://github.com/hugohu789-droid/fleetcheck/pull/91) (squashed as 5b89286), a rules PR: `GET /api/dashboard` was labelled Org Admin but guarded by `dashboard:read`, which the Org User holds, so an Org User would have read the subscription that SPEC 3.3 hides from them; `POST /api/todos` limited what an Org User sees but not what they create; the contract picked a side of the SPEC 3.3 against SPEC 13 question on which vehicles an Org User reads while leaving it open. The round 1 fix still left an Org User's to-do with no vehicle and no assignee unseen by its creator.
- How it was caught: design review rounds 1 (must-fix) and 2 (should-fix) on #91.
- Fix: commit 5e7e1c2 on #91, with Hugo's answers (2026-12-09); the round 2 bug is on the part 2 screens line, the other findings on their task lines and under "Noted for later iterations".
- Guard added: none new; the design review caught them. Proposed `CLAUDE.md` line (How to work on a task, step 3): "A contract names, for each role holding its permission, what that role gets."

## 2026-12-09 #87 and #88 bookkeeping: an agent-log Fix line that claims too much
- What happened, in PR [#89](https://github.com/hugohu789-droid/fleetcheck/pull/89) (squashed as a8a4828): the #88 entry's "Fix:" line says Hugo agreed to fold in round 1's should-fixes, where only the wording and test-rule ones were folded in.
- How it was caught: review round 1 on #89 (should-fix: wording).
- Fix: logged under "Known issues (not fixed yet)" in `docs/iterations.md` (Comment and doc wording).
- Guard added: none.

## 2026-12-09 Live mock list: a start-up that can blank the site, and untested start-up branches
- What happened, in PR [#90](https://github.com/hugohu789-droid/fleetcheck/pull/90) (squashed as e5eb485): `main.ts` awaits the live MSW start unguarded, so a service worker that cannot register would stop the app mounting once the list has entries; the start-up branches and the "not finished" endpoints have no test; the tests' segment matching is stricter than MSW's runtime matching.
- How it was caught: review round 1 on #90 (should-fix: bug, missing test).
- Fix: the start-up guard is a fix-now task right after the mock screens line in `docs/iterations.md`; the rest is under "Known issues (not fixed yet)".
- Guard added: none yet; the fix PR adds the test.

## 2026-12-09 Live mock list rules: lines left contradicting the new rule, and a stale-list test that could not hold
- What happened, in PR [#88](https://github.com/hugohu789-droid/fleetcheck/pull/88) (squashed as 260363a), a rules PR:
  - The new SPEC 6.3 sub-bullets mock a resource listed whole, built endpoints included, but `CLAUDE.md`, the earlier SPEC 6.3 sentence, `docs/frontend.md` and the task line still said only unbuilt endpoints are mocked, and the kept `docs/iterations.md` lines still described the old test ("no listed endpoint in OpenAPI").
  - The stale-list rule "a resource listed whole still misses at least one contract endpoint" compared paths only, so it could not see fields, filters or sort a contract adds, and nothing checked that every endpoint of a resource listed whole is on the list.
  - The fix (f8bf578) left open whether entries match by method as well as path, and kept the sentence "the test fails until the list is updated", which no longer holds for a resource listed whole.
- How it was caught: design review rounds 1 and 2 on #88 (should-fix; no must-fix).
- Fix: commit f8bf578 on #88 (Hugo agreed to fold round 1's should-fixes in). Round 2's should-fixes are on the part 1 screens line and the known-issues list in `docs/iterations.md`; the problem `type` placement is on the Organisation management API line.
- Guard added: none new; the design review caught them. Earlier proposed line (#77): "When a change alters behaviour, search comments, docs and test fixtures for the old behaviour."

## 2026-12-09 #85 and #86 bookkeeping: an agent-log entry that leaves out two slips
- What happened, in PR [#87](https://github.com/hugohu789-droid/fleetcheck/pull/87) (squashed as a6a6562): the #86 entry leaves out two doc defects (the Org Admin lists without paging; the `/status` wording that revoked tokens on every change) and says every round 1 should-fix is on a task line, where one is on the known-issues list.
- How it was caught: review round 1 on #87 (should-fix: wording).
- Fix: logged under "Known issues (not fixed yet)" in `docs/iterations.md` (Comment and doc wording).
- Guard added: none.

## 2026-12-08 Mock screen contracts: write requests that left open what the caller controls, and two holes in the fixes
- What happened, in PR [#86](https://github.com/hugohu789-droid/fleetcheck/pull/86) (squashed as 3d5c950), a rules PR:
  - The contracts said "Organisation fields", "Subscription fields" and "Payment fields" for the write requests without listing them, so a builder could have let an edit set an organisation's status (no token revocation) or a payment its `kind` and `refundOf` (no refund limit).
  - The duplicate-email answer and the Org Admin's view of who on the platform changed a subscription were left undecided; both were decided by Hugo.
  - The fix for the duplicate email relied on an order of checks it did not state, so the public shared Org Admin could have probed real emails; and the refund route did not refuse a refund's ID, so refunds could add up to more than their payment.
- How it was caught: design review rounds 1 and 2 on #86 (must-fix); round 3, agreed by Hugo, was clean.
- Fix: commits 7180d12 and ca42f59 on #86. The round 1 should-fixes are on the lines of the tasks they affect in `docs/iterations.md`.
- Guard added: none new; the design review caught them. Proposed `CLAUDE.md` line (How to work on a task, step 3): "A contract for a write request lists its fields; every field it does not list is set by the server."

## 2026-12-08 Profile page: tests that read the answer before it came, and form rules that do not quite match the API
- What happened, in PR [#84](https://github.com/hugohu789-droid/fleetcheck/pull/84) (squashed as df3821d):
  - The new profile tests checked the result after a single `flushPromises`, which was enough locally but not on the CI runner, where the MSW answer came later; 7 tests failed in CI on the first push.
  - The change-password form's length rules use Naive UI's `min`/`max`, which count a surrogate pair as one character where the API counts UTF-16 units, while a comment says they are the API's rules.
  - Every error but 400, 403 and 429, a 500 included, is shown as "could not be reached", and a test asserts it.
  - A comment says no password stays in the page after the drawer closes, but the fields are emptied only when it opens; `useChangePassword` and the drawer's close paths have no tests of their own.
- How it was caught: the CI frontend job (the timing); review round 1 on #84 (should-fix: bug, wording and missing test).
- Fix: commit 615137d on #84 makes each test wait for the state it checks (`vi.waitFor`), with the same assertions; the review findings are under "Known issues (not fixed yet)" in `docs/iterations.md`.
- Guard added: none new; CI caught the timing. Proposed `CLAUDE.md` line (Code style, front end): "A component test that waits for an HTTP answer waits for the state it checks (`vi.waitFor`), never for a fixed number of flushes."

## 2026-12-08 #82 bookkeeping: an agent-log entry that undercounts
- What happened, in PR [#83](https://github.com/hugohu789-droid/fleetcheck/pull/83) (squashed as e413b98): the #82 entry says one condition of the "another Super Admin" check has no test, where the review named two, and leaves out the design-round slips and the iterations line #82 promised but did not write.
- How it was caught: review round 1 on #83 (should-fix: wording).
- Fix: logged under "Known issues (not fixed yet)" in `docs/iterations.md` (Comment and doc wording).
- Guard added: none.

## 2026-12-08 Old Super Admin retirement: a wrong security log reason in the design, and a start-up step that stopped the API without a database
- What happened, in PR [#82](https://github.com/hugohu789-droid/fleetcheck/pull/82) (squashed as 4ce5d6b):
  - The design closed the sign-in race by filtering `IssueForSignInAsync` on `status = 'Active'`, but a refused sign-in would still have been recorded as `PasswordChangedDuringSignIn`, wrong data in the security log (FR-L2).
  - The first code resolved the database context and opened its connection outside any guard, so with a missing or malformed connection string the new start-up step threw and the API did not start, where it must start and report the database down.
  - Two new files were written with CRLF line endings, so `dotnet format --verify-no-changes` failed the local checks.
  - The guard then added catches every exception but cancellation, wider than the database errors `docs/backend.md` allows, and one condition of the "another Super Admin" check has no test.
- How it was caught: design review round 1 on #82 (must-fix); `HealthEndpointTests` and `dotnet format` in the local checks before the push; code review round 1 (should-fix: bug and missing test).
- Fix: the design was corrected before any code (`SignInIssue`, with `InactiveAccount` recorded and tested); commit d1865c2 on #82 for the guard; the line endings before the push. The round 1 findings are under "Known issues (not fixed yet)" in `docs/iterations.md`.
- Guard added: none new; the design review step, `HealthEndpointTests` and `dotnet format` caught them.

## 2026-12-08 FleetAdmin from secrets: a design that broke the PlatformQuery rule, a push with failing checks, and tests that prove less than they say
- What happened, in PR [#79](https://github.com/hugohu789-droid/fleetcheck/pull/79) (squashed as ba294f0):
  - The design (and the #80 rules text) had the start-up step look for an organisation user with FleetAdmin's email through `PlatformQuery`, which only handlers reached from Super-Admin-only actions may take; the first code failed `PlatformQueryCallerTests`. The code now checks each organisation inside `TenantScope.For`, but the `CLAUDE.md` line #80 added still names the old use.
  - Private constants were named without the `_` prefix (IDE1006), so `dotnet format --verify-no-changes` failed; the PR was marked ready before the failed check chain was read.
  - `TwoCreatorsAtOnceWriteOneRowAndNeitherFails` does not show that the unique-violation branch runs, the log test does not read exception text, and the deploy check's comment claims the same checks as the validator for every value.
- How it was caught: `PlatformQueryCallerTests` and `dotnet format` in the local checks before the push; the rest by review round 1 on #79 (should-fix: missing test and wording).
- Fix: commits 59ddfe0 (tenant-scope check) and 44df789 (names) on #79; the review findings are under "Known issues (not fixed yet)" in `docs/iterations.md`.
- Guard added: none new; `PlatformQueryCallerTests` and IDE1006 (`dotnet format` in CI) caught the first two before merge.

## 2026-12-08 Validation error keys: comments describing the old keys were left in place, and a test comment claimed more than it checks
- What happened, in PR [#77](https://github.com/hugohu789-droid/fleetcheck/pull/77) (squashed as 82583e0): the change made every error key camelCase but left two comments stating the old behaviour: `CamelCaseQueryParameters` ("the validation error keys stay as they are") and `useForm.ts` (keys matched without case "since the API names them as its C# properties"). The front-end test fixtures still sent PascalCase keys. `ErrorKeyTests` and `PublishedErrorKeys` said the test fails if any endpoint answers another key, though it checks only the key's shape, and skips an operation that never answers 400. Three null-forgiving operators had no comment saying why.
- How it was caught: review round 1 on #77 (should-fix: missing test and wording).
- Fix: logged under "Known issues (not fixed yet)" in `docs/iterations.md`, for the fix pass after the features.
- Guard added: none. Proposed `CLAUDE.md` line (Code style): "When a change alters behaviour, search the comments, docs and test fixtures for statements of the old behaviour, and update them in the same PR."

## 2026-12-08 415 request checks: the design misread which rate limits an unread sign-in body uses
- What happened, in PR [#74](https://github.com/hugohu789-droid/fleetcheck/pull/74) (squashed as a8fc8d3): the design said a sign-in refused with 415 counts only on the client IP's limit of 30, because no email is read, and planned a test of 30 attempts. An unread body passes no email, which `LoginRateLimiter` turns into the IP's shared empty-email key with 10 permits, so the 11th attempt gets 429 and the planned test could not have passed; the stated bound on security log rows was wrong too.
- How it was caught: design review round 1 on #74 (must-fix), before any code.
- Fix: the design and the test were corrected before the code (the test now expects 415 ten times, then 429, then the IP's 30).
- Guard added: none new; `LoginRateLimitTests.UnreadableBodiesCountTowardsTheIpLimit` already pinned this behaviour, and the design review step (`CLAUDE.md`, step 3) caught the misreading.

Older entries: [docs/archive/agent-log-2026-12.md](archive/agent-log-2026-12.md).
