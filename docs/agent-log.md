# Agent log

Mistakes made by AI coding agents that were caught, how they were caught, and the guard added so they cannot come back. Format is described in `CLAUDE.md`.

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

## 2026-12-07 Shared-account rename: a replaced test lost its only email guard
- What happened, in PR [#69](https://github.com/hugohu789-droid/fleetcheck/pull/69) (squashed as 4b455fc): the agent replaced `TheOrgAdminMayRenameADemoAccountButNotItsEmail`, which SPEC FR-A4 had made wrong, with refusal tests. The old test was the only one that sent an `email` with a rename that succeeded and checked the stored email was unchanged; afterwards the email was sent only with refused (403) renames, where nothing is saved, so mapping `Email` in `UpdateUserRequest` would have left every test green. Design round 1 had asked to keep the email in the replacement; the code did not keep it in a successful rename. A comment in `DemoAccountRules` also named a Super Admin platform path that does not exist.
- How it was caught: design review round 1 and review round 1 on #69 (should-fix: a weakened test, `CLAUDE.md` step 9), and the comment in review round 1.
- Fix: commit 50bb616 on #69: `ASharedOrgAdminMayStillRenameANonSharedUser` sends `email` and checks the stored email is unchanged. The comment is on the follow-up list (wording).
- Guard added: none new; the reviewer's check for a deleted, skipped or weakened test (`CLAUDE.md`, step 9) is what caught it.

## 2026-12-07 Rules for shared accounts and subscriptions: security holes and a contradiction in the first draft
- What happened, in PR [#68](https://github.com/hugohu789-droid/fleetcheck/pull/68) (squashed as 4ce5d14), a rules PR the agent wrote from Hugo's plan change:
  - Letting the public shared Org Admin create and edit users opened an email oracle and email squatting across organisations, FleetAdmin's secret email included.
  - A password reset left the account's sessions alive, and the text did not say where "must change password" is checked.
  - User creation did not say how the first password is set, and a shared account created with the mark could never clear it.
  - The Super Admin's writes to an organisation's rows contradicted SPEC 7.1 rule 1 (no organisation from the route); the first fix listed only some of those writes, leaving FR-T1 and FR-T5 still in conflict, and CLAUDE.md said more than SPEC.
- How it was caught: design review round 1 on #68 (4 must-fix) and round 2 (1 must-fix), before the PR merged.
- Fix: commits 14fed5b and c59dc62 on #68: test-domain emails for a shared Org Admin; a reset revokes the account's refresh tokens and the mark is read from the database on every request; creation works like a reset; one exception in SPEC 7.1 rule 1 and CLAUDE.md for every Super Admin endpoint under `/api/platform/organisations/{organisationId}/...`.
- Guard added: the SPEC and CLAUDE.md rules themselves; their tests come with the tasks that build them (`docs/iterations.md`). None for writing rules text with holes; the design review step (`CLAUDE.md`, step 3) is what caught it.

## 2026-12-07 Users, PR B: break proofs that could not fail, a proof run left behind, and test gaps in the design
- What happened, in PR [#67](https://github.com/hugohu789-droid/fleetcheck/pull/67) (squashed as dac4d62):
  - Two break proofs in the design could not turn a test red: changing the policy to `user:read` (the Org User and the Super Admin lack both permissions, so the 403 tests pass either way) and "re-read the version before the save" (no planned test fails with it). The agent replaced them with plain `[Authorize]` and "reload the database values and save again on conflict", and said so in the PR.
  - The agent stopped a break-proof run by stopping its shell, which left the Python proof script running. A second run started beside it, the two interleaved, and break edits were left in three working-tree files (`UsersController`, `UpdateUserRequestValidator`, `UserUpdates`).
  - Design round 1 found test gaps: names with a NUL character or unpaired surrogates (500, not 400), a same-name save, the 200-character limit after trimming, no Domain test for `Rename`, and a malformed `rowVersion`; round 1 of the code review repeated the last one.
- How it was caught: the break proofs by the agent when it ran them (the tests stayed green); the leaked edits by the check chain, which failed to build (CS8360); the test gaps by design review round 1 and review round 1 on #67.
- Fix: the leaked edits were reverted with `git checkout --` on the three files, the agent checked that no Python process was left, and the proofs were rerun alone with the same results. The test gaps are on the follow-up list in `docs/iterations.md`.
- Guard added: the `CLAUDE.md` line under the break-and-revert rule: "Never stop a break-proof run part-way; if one is stopped, check that no proof process is still running and that `git status` is clean before the next run." (#68)

## 2026-12-07 Users, PR A: a cross-tenant test that checked the page but not the count
- What happened, in PR [#66](https://github.com/hugohu789-droid/fleetcheck/pull/66) (squashed as 56fa495): the design's cross-tenant test for `GET /api/users` checked only the users returned. The list makes two queries, the page and the count, so a count taken without the tenant filter would have told organisation A how many users B has, and the planned test would still have passed.
- How it was caught: design review round 1 on #66 (must-fix), before any code.
- Fix: revision 2 of the design; the test gives A and B different numbers of users and checks both `items` and `total` against A's users read in A's scope, and a break proof that leaves only the count unfiltered turned it red.
- Guard added: `TenantIsolation/UserReadTenantTests.TheListHoldsOnlyTheOwnUsersAndCountsOnlyThem`.

## 2026-12-07 Audit log: rows a failed save left behind, a forgery test too weak, and the process out of order
- What happened, in PR [#64](https://github.com/hugohu789-droid/fleetcheck/pull/64) (squashed as db76a42):
  - Design round 1 found two must-fix defects in the design text:
    - the audit rows could stay in the change tracker after a failed save (a later interceptor throwing, a conflict, a constraint, a cancellation), so a later save on the same context, possibly in another organisation's scope, would write them;
    - the planned cross-tenant test sent the other organisation's tenant ID, which `TenantOwnershipInterceptor` stops anyway, not the strongest forgery (the own tenant ID, the other record's ID and its real row version), and a change-password test that could not fail.
  - Design round 2 found a break proof the design claimed but no test could show (the tenant check when an audit row is built).
  - The agent fixed design round 1's two should-fixes inside the PR, where step 9 says should-fixes go to the follow-up list.
  - The agent wrote the code before the tests, against step 4.
  - The first run of the break proofs happened while the disk was full, so test containers failed to start; the script recorded only the names of failing tests, so a container failure could have passed for a proof.
- How it was caught: design review rounds 1 and 2 on #64; the order of work and the should-fixes by the agent, after the fact; the disk by a run of the checks failing with an I/O error.
- Fix:
  - The design was revised (revision 2) before any code: every save first detaches audit rows still Added, and the Failed and Canceled hooks detach too; the tests send the strongest forgery as Modified and as Deleted and check the next save writes only its own row.
  - The proof that no test can show is not claimed; it is on the follow-up list.
  - The break proofs were rerun on a free disk, with the script flagging any container or disk failure.
- Guard added: `AuditLogTenantTests.TheStrongestForgeryOfAnotherOrganisationsRecordFailsAndRecordsNothing` and the four `AfterA…TheNextSaveWritesOnlyItsOwnRows` tests in `AuditLogTests`; the proof script's container check. None for the order of work.

## 2026-12-07 Security log, PR C: a known gap copied into new code, and a test that never checked its status
- What happened, in PR [#62](https://github.com/hugohu789-droid/fleetcheck/pull/62) (squashed as 0ec8bbc):
  - The change-password filter reused `RequestChecks.Refused` and `RateLimitRefusals` from #61, so it took on #61's two open follow-ups: a 415 writes no row though the remarks say request-check refusals are recorded, and the rate-limit mark is set before its row is saved. The agent noted this in the PR description instead of narrowing the remarks.
  - `ChangePassword` picks the DemoAccount reason by repeating the Domain's demo check instead of taking it from the Domain refusal.
  - A cross-tenant theory asserted the row but not the response status.
- How it was caught: review round 1 on #62 (should-fix findings).
- Fix: not yet; all are on the follow-up list in `docs/iterations.md`, for the iteration's follow-up PR.
- Guard added: none yet; the follow-up adds a non-JSON content-type test on both endpoints and the status assertion.

## 2026-12-07 Security log, PR B: a clock read directly, and a refusal the log missed
- What happened, in PR [#61](https://github.com/hugohu789-droid/fleetcheck/pull/61) (squashed as bcce989):
  - `RateLimitRefusals` reads `Stopwatch` directly for its sweep, where docs/backend.md says to inject `TimeProvider`, and no test covers the sweep.
  - The filter's remarks say it records sign-ins refused by the request checks, but a sign-in MVC refuses with 415 (wrong Content-Type) writes no row.
- How it was caught: review round 1 on #61 (should-fix findings).
- Fix: not yet; both are on the follow-up list in `docs/iterations.md`, for the iteration's follow-up PR.
- Guard added: none yet; the follow-up adds a test of the sweep with a fake `TimeProvider` and a test of a non-JSON sign-in.

## 2026-12-07 Security log, PR A: a design that did not hold, a constraint that let NULL through, and a merge out of order
- What happened, in PR [#59](https://github.com/hugohu789-droid/fleetcheck/pull/59) (squashed as b0d0dd0):
  - Design round 1 found six must-fix defects in the design text:
    - the rate-limit dedupe was tied to a clock rather than to the limiter's windows, and claimed with check-then-add;
    - a user foreign key that a refusal for a missing account would break;
    - `ISecurityLog.Add` trusted the current tenant at save time instead of the event's;
    - a caller-controlled user agent could make a right-password change fail;
    - a forgery test that would pass with broken code.
  - Design round 2 found two more:
    - sign-in kept the tenant of any bearer token sent with it, so a wrong password for another organisation's user got 500 where other emails got 401, a way to learn which emails exist;
    - the design dropped the audit columns SPEC 8 requires.
  - While writing the tests, the first reason check constraint let a refusal with no reason through: `NULL IN (...)` is NULL, and a check constraint passes NULL.
  - The agent squash-merged #59 before rules PR [#60](https://github.com/hugohu789-droid/fleetcheck/pull/60), which #59's comments cite and its description said must merge first. Hugo had said #60 was merged; the agent's merge command printed #60's state, OPEN, and merged anyway, because nothing in the command stopped on it.
- How it was caught: design review rounds 1 and 2 on #59; the constraint by `SecurityLogStorageTests.TheDatabaseRefusesAReasonThatDoesNotBelongToItsEvent`, before the first commit; the merge order by the agent, reading the command's output after the merge.
- Fix:
  - The design was revised in revisions 2 and 3, before any code.
  - `reason IS NOT NULL` was added to each refusal's branch of the constraint, in bbdaeab.
  - Hugo merged #60 right after, so `main` was without the cited rule for a few minutes and no code depended on it.
- Guard added:
  - The constraint test above, and `SecurityLogTenantTests`, which sends organisation A's own token with sign-ins for other accounts (the break proof without `[IgnoresAccessToken]` fails it).
  - For the merge order, none in the repository. Proposed `CLAUDE.md` line, under Merging: "When a PR must merge after another, check that the other's state is exactly MERGED in the same command that merges, and stop if it is not."

## 2026-12-07 An agent-log guard that was only a promise
- What happened: in PR [#55](https://github.com/hugohu789-droid/fleetcheck/pull/55), the #54 entry gave "the agent now runs the checks from the worktree it pushes from" as its guard. Nothing in the repository enforces that.
- How it was caught: review, reviewer round 1 on #55 (a should-fix). Round 1's must-fix, a test failing under load, was in older code; it has its own entry (#58).
- Fix: on the follow-up list (`docs/iterations.md`).
- Guard added: none yet. The follow-up is to say so in that entry or propose a `CLAUDE.md` line.

## 2026-12-06 A start-up test that failed under load with the wrong exception
- What happened: `SigningKeyTests.OutsideDevelopmentTheApiDoesNotStartWithoutAUsableKey` (from the signing-key task) checked an unusable key through `WebApplicationFactory`. When the host fails at start, the factory can read the app's service provider after the app has disposed it, and then reports `ObjectDisposedException` instead of the start-up error. Under load the test failed (once in six concurrent runs), which blocked #55's review.
- How it was caught: review, reviewer round 1 on PR [#55](https://github.com/hugohu789-droid/fleetcheck/pull/55) (a full run failed), then a reproduction that named the test.
- Fix: PR [#58](https://github.com/hugohu789-droid/fleetcheck/pull/58) (15e409d): the test starts the built API as its own process and checks its exit code and output.
- Guard added: the test itself, which fails if the key check is removed (break proof on #58) and passed ten runs under load. No new rule: a test of a host that must fail to start now runs the real process.

## 2026-12-06 Review-process rules: steps that could not all be followed
- What happened: in rules PR [#54](https://github.com/hugohu789-droid/fleetcheck/pull/54):
  - commit 1e31566 asked for edits to `docs/iterations.md` after the final review, so the merged head could never be the reviewed one;
  - a0fa18f added a sixth must-fix kind Hugo had not asked for;
  - later commits left contradictions: a weakened test or extra scope could be neither fixed nor merged, deferred should-fixes still blocked "done", and only the final report had to be posted, though later rounds needed the earlier ones.
  - The first push of the PR was made without running the checks.
- How it was caught: review, rounds 1 to 3 on #54; the missed checks by the agent itself.
- Fix: a0fa18f, 32890f8, 058b52c and 5a1571b (squashed as 0e3dcd8).
- Guard added: `CLAUDE.md` How to work on a task, steps 8 to 11 (each round's report posted; no commits after the final report; list updates in the next PR). The push rule was already there; the agent now runs the checks from the worktree it pushes from.

## 2026-12-06 Security log rules: gaps the code would have had to fill
- What happened: in rules PR [#53](https://github.com/hugohu789-droid/fleetcheck/pull/53), commit 01d8c15, the FR-L2 detail:
  - put rows with no organisation in a tenant-owned table, which needs a NOT NULL tenant, without saying how they are stored or kept from Org Admins;
  - recorded every rate-limited request, so anyone over the sign-in limit could add a row per request;
  - left the reason free text, some refusals unplaced, and the timing of different refusal writes unaddressed.
- How it was caught: review, rounds 1 to 3 on #53.
- Fix: ce5a6ce, fe2328b and 3f73313 (squashed as 767e08f): `platform_security_log`; one row per rate-limit key and window; reason codes; every refusal placed; no timing difference between refusal reasons.
- Guard added: the SPEC text itself; the design review now required before security code (`CLAUDE.md` step 3) puts such gaps in front of the reviewer before any code.

## 2026-12-06 Change password: an over-named tenant test, an untested check order, and a review round past the limit
- What happened: in PR [#52](https://github.com/hugohu789-droid/fleetcheck/pull/52), up to commit d6b7f72:
  - `BsIdsInTheBodyAndQueryChangeAsOwnPasswordNotBs` sent B's IDs only in the body, not in the query string its name claims;
  - no back-end test showed the request checks come before the demo refusal (FR-A3), so moving the demo check first would have failed only the mock test;
  - the mock accepted a new password of only white space, which the API refuses;
  - two agent-log entries named no fix commit.
  Also, round 5 was past the three review rounds after which a remaining must-fix means stopping to ask Hugo; the agent fixed it and ran round 6 instead of asking first.
- How it was caught: review, reviewer rounds 5 (a must-fix and should-fixes) and 6 (should-fixes) on PR #52; the round limit by the agent itself after round 5.
- Fix: commits c9e6501 and 6de2769, and the mock fix in this PR's round 6 commit. Merging waits for Hugo's answer.
- Guard added: the query string in the tenant test; `ADemoAccountWithAnInvalidNewPasswordIs400NamingOnlyTheNewPassword` (organisation and Super Admin; both fail with the new-password minimum removed); the mock white-space test. No new rule: CLAUDE.md step 7 already sets the round limit.

## 2026-12-06 Change password: token rows locked in scan order, and comments that claimed more
- What happened: in PR [#52](https://github.com/hugohu789-droid/fleetcheck/pull/52), commit d3511a4, the change locked the account's token rows FOR UPDATE with no ORDER BY, while the cleanup job locks in ID order; the remarks on `PasswordChanges` and `ChangePassword` said no two paths could wait on each other in a cycle, which the code did not guarantee.
- How it was caught: review, reviewer round 4 on PR #52 (a should-fix).
- Fix: commit d6b7f72: both token lock queries `ORDER BY id`; the remarks say a deadlock over token rows with logout or revocation is not ruled out.
- Guard added: none beyond the corrected comments; ordering `RevokeUnrevokedAsync` is to be revisited with FR-U1 (disabling users).

## 2026-12-06 Change password: a dropped connection could confirm a right guess
- What happened: in PR [#52](https://github.com/hugohu789-droid/fleetcheck/pull/52), up to commit 8468b9f, the save after a right current password used the request's cancellation token. A right guess is answered later than a wrong one (one more hash, then the save), so a caller with a stolen access token could drop the connection when no quick 400 came back; the save was cancelled and rolled back, confirming the guess with nothing changed. The comment on `ChangePassword` said nothing the caller could do would make the change fail. Also, no test showed the rate limit is per account rather than per session.
- How it was caught: review, reviewer round 3 on PR #52 (a must-fix and a should-fix).
- Fix: commit 25a80ae: once the password is found right, the hash, locks, save and commit run with `CancellationToken.None`.
- Guard added: `ACallerWhoDropsTheConnectionAfterARightGuessStillChangesThePassword` (fails with the request's token on a temporary branch) and `TheLimitIsPerAccountNotPerSession`. No new rule: for a check that must not reveal its answer, the agent now lists what the caller controls (timing, connection, retries), not only other requests.

## 2026-12-06 Change password: opposite lock orders, and a test that could not tell two limits apart
- What happened: in PR [#52](https://github.com/hugohu789-droid/fleetcheck/pull/52), commit 6668d96:
  - a password change locked the account row and then the tokens, while a rotation updated its old token and then inserted the successor, whose foreign key check waits on the account row: opposite orders, so the two could deadlock and the change fail after a right current password. A comment said no such cycle could happen;
  - `ItIsSeparateFromTheSignInLimit` made seven requests in all, under the sign-in limit of ten, so it would pass even if the two limits were one counter.
- How it was caught: review, reviewer round 2 on PR #52 (two must-fixes).
- Fix: commit 0008c3b: a rotation takes the account row FOR KEY SHARE before it touches its token, so every path takes the account row first; the comment says which paths take which locks. The limit test is two tests, each using one limit up and showing the other untouched.
- Guard added: `ARefreshThatHoldsTheAccountBeforeTheChangeFinishesFirstAndItsNewTokenIsSignedOut` and `ALogoutThatWaitsOnTheChangeDoesNotMakeItFail` in `ChangePasswordTests`; `ChangeAttemptsDoNotCountTowardsTheSignInLimit` and `SignInsDoNotCountTowardsTheChangeLimit` in `ChangePasswordRateLimitTests`. No new rule: when code takes more than one lock, the agent lists every other path that locks the same rows, with its order.

## 2026-12-06 Change password: two races left a right guess or an old password working
- What happened: in PR [#52](https://github.com/hugohu789-droid/fleetcheck/pull/52), commit 61ac8b3:
  - sign-in checked the password and then issued its refresh token in a separate save, so a sign-in with the old password that finished just after a password change kept a session the change never saw (FR-A3: every other family revoked);
  - the change revoked tokens with optimistic retries: a session rotating its token in a loop could make every try fail, and the 500 (or a 409 on the account row) came only after a right current password, so it confirmed a guess without changing anything, contrary to the comment on `ChangePassword`.
- How it was caught: review, reviewer round 1 on PR #52 (two must-fixes).
- Fix: commits 6668d96 and f9aa45f: the change holds row locks in one transaction (the account row FOR UPDATE before the password is checked, which also holds off every new token through the tokens' foreign key to it, then the account's tokens FOR UPDATE); sign-in issues its token only while the stored hash is still the one it checked, under FOR SHARE on the account row.
- Guard added: `ChangePasswordTests` race tests, each ordering made with an interceptor and a readiness check on `pg_stat_activity`: a refresh waiting on the change, a refresh committing while the change waits, a sign-in waiting on the change (Super Admin), a sign-in holding the account first, and a failure before the commit.

## 2026-12-06 Change password rules: the current password had no length limit
- What happened: in rules PR [#51](https://github.com/hugohu789-droid/fleetcheck/pull/51), commit d1a63a0, the request checks limited only the new password. An empty or very long current password would reach the password hasher, which the 256-character cap on sign-in exists to protect.
- How it was caught: review, reviewer round 4 on PR #51 (a should-fix).
- Fix: commit 0daa012 (SPEC: the current password is given and at most 256 characters).
- Guard added: `TheCurrentPasswordIsGivenAndAtMost256Characters` in `Integration.Tests/Auth/ChangePasswordTests`, with the change-password endpoint.

## 2026-12-06 Change password rules: an order of checks that leaked the password, and a guarantee it did not give
- What happened: in rules PR [#51](https://github.com/hugohu789-droid/fleetcheck/pull/51):
  - commit 81fd8f3 checked the current password before the new password's length (found when round 3 reviewed head 3ad3cfa), so a stolen token could confirm a guess without changing anything, by sending a one-character new password; the order also put the validator after the handler, against `docs/backend.md`;
  - commit d1a63a0, the fix, said a right guess "can never be confirmed without the owner noticing", which is not true when the guess comes from the owner's own browser (their session is the one kept);
  - commit 0daa012 cited FR-A1 for a 256-character cap that FR-A1 did not state.
- How it was caught: review, reviewer round 3 on PR #51 (a must-fix) and round 5 (a must-fix and a should-fix).
- Fix: commits d1a63a0, 0daa012 and 637671a: request checks first, then the demo 403, then the current password; the sentence says only what the order guarantees; FR-A1 states the 256 cap.
- Guard added: none yet (SPEC only). The change-password task line in `docs/iterations.md` now requires two tests: a request with an invalid new password gets 400 naming only the new-password field, the same whether the current password sent is right or wrong, and a demo account with a valid new password and a wrong current password gets 403. No new rule: the agent now checks, for each order of checks, which answer each check gives away.

## 2026-12-05 Login rate limit: no test that a window ends
- What happened: in PR [#50](https://github.com/hugohu789-droid/fleetcheck/pull/50), up to commit 7b1189b, no test showed that refused sign-in attempts are allowed again when the one-minute window ends (SPEC FR-A1, fixed windows). A window that never ended, or one far longer, passed every test except the `Retry-After` value.
- How it was caught: review, reviewer round 4 on PR #50 (a should-fix).
- Fix: commit b9cc56c. The window length is a constructor argument; a test runs a two-second window and shows the right password is allowed again once it ends.
- Guard added: the test. With every window an hour long, it failed on a temporary branch, with the two `Retry-After: 60` tests. The reviewer's suggested break (`AutoReplenishment = false`) still passes, rightly: the partitioned limiter replenishes such limiters itself.

## 2026-12-05 Login rate limit: unbounded counter keys, and two comments that were not true
- What happened: in PR [#50](https://github.com/hugohu789-droid/fleetcheck/pull/50), commit c78a600:
  - the IP-and-email limiter came first in the chain and the email was used as sent, so one client could create a counter for every made-up email, of any length, even after its IP was over the limit (memory exhaustion);
  - a comment said the security log (FR-L2) records refused attempts, but a refused attempt never reaches the Login use case, and FR-L2 is not built;
  - a comment said `Retry-After` is the seconds until the window ends, but the built-in fixed-window limiter gives the window length (60 s); the tests accepted 1 to 60, so they did not notice.
- How it was caught: review, reviewer round 1 on PR #50 (three must-fixes).
- Fix: commit 3860d4b. The IP limiter comes first; emails longer than any valid one share one key; the comments say what happens and the FR-L2 work is noted in `docs/iterations.md`; the tests assert `Retry-After: 60`.
- Guard added: tests for over-long emails sharing a counter and for unreadable bodies counting on the IP; each failed on a temporary branch, with the over-long key removed and with the chain order swapped back. No new rule: the agent now asks, for every key or cache filled from input, what bounds its size and count.

## 2026-12-05 Sign-in page text sizes outside the type scale
- What happened: in PR [#49](https://github.com/hugohu789-droid/fleetcheck/pull/49), commit c702f89, the brand name on the sign-in page was 28 px and the role on each demo card 13 px. Neither size is in the type scale of `docs/design-system.md` section 3 (20/600, 15/600, 14 and 12).
- How it was caught: review, reviewer round 2 on PR #49 (a should-fix).
- Fix: commit 7a07278. The brand name uses the page-title style (20/600) and the role the `.caption` class (12 px).
- Guard added: none automatic; the agent now checks each `font-size` in a changed style against section 3. A test that every `font-size` in `src/**/*.vue` is on the scale is proposed for the next rules PR.

## 2026-12-05 A test named "as an info alert" that checked no type
- What happened: in PR [#49](https://github.com/hugohu789-droid/fleetcheck/pull/49), commit c702f89, the test "shows the wake-up note as an info alert" checked the `n-alert` class, `role="alert"` and an icon. Naive UI gives every alert all three, and shows the type in no class or attribute, so a warning or error alert passed. The grouping comment also said an organisation named "Platform" stays apart from the account with none, but no test had such an organisation.
- How it was caught: review, reviewer round 1 on PR #49 (a must-fix and a should-fix).
- Fix: commit 8d4bbc6. The test reads the alert component's `type` prop, and a `DemoAccountList` test puts an organisation named "Platform" next to an account with none.
- Guard added: the tests. Both failed on a temporary branch with `type="warning"` and the group keyed by its label. No new rule: CLAUDE.md already says a test must fail when the code is wrong. The agent now breaks the property a test's name claims before trusting the test, not only the parts it asserts.

## 2026-12-05 Menu labels and the drawer closing left untested
- What happened: in PR [#48](https://github.com/hugohu789-droid/fleetcheck/pull/48):
  - the menu test checked only that each group's label key started with `menu.groups.`, and that each entry had an icon, which the type already forces. A renamed or missing label, or a wrong icon, passed;
  - the drawer closed after a pick only through `NavMenu`'s `navigate` event (commit f19d871), and no unit test picked an entry in the drawer. Only the screenshot run, which CI does not run, did.
- How it was caught: review, reviewer round 5 on PR #48 (two should-fixes).
- Fix: commit fd30051. The menu test now compares every entry with the design-system section 5 table: group label, label, route and icon, the icon by identity, because lucide exports one icon under several names. A new layout test picks an entry in the drawer and checks the route and that the drawer closes.
- Guard added: the tests. They failed on a temporary branch with a group renamed, the Reports icon swapped and the drawer's `navigate` handler removed.

## 2026-12-05 Coming soon pages promising iterations no plan names
- What happened: in PR [#48](https://github.com/hugohu789-droid/fleetcheck/pull/48), commit 0719b80, the Coming soon page told visitors that Users was planned for I1 and Telematics for I5. SPEC 13 and `docs/iterations.md` name no users screen (I1 builds the users API only) and no devices or providers screen (I5 builds the webhook and the live map). The test fixed these guesses in place. Its Coming soon test was also named "shows its icon" but only checked that some icon was drawn.
- How it was caught: review, reviewer round 3 on PR #48 (two should-fixes). Rounds 1 and 2 had checked the same values against the iteration names and passed them.
- Fix: commit f68138d. Users and Telematics have no planned iteration, so the page says only that they are not built yet, and the test checks each entry's own icon class.
- Guard added: the tests. They failed on a temporary branch with a fixed icon and Users back on I1. No new rule: CLAUDE.md already says not to invent what SPEC does not say. The agent now checks that a planned value names the screen itself, not only the iteration's topic.

## 2026-12-05 Hidden tab stops in the collapsed menu, Ctrl-click moving this tab, a header comment
- What happened: in PR [#48](https://github.com/hugohu789-droid/fleetcheck/pull/48), commit f19d871 (the round 1 fix):
  - collapsed, each entry's link stayed in its label, which Naive UI hides (opacity 0). A keyboard user tabbed onto invisible links with no visible focus. Naive UI also removes the outline from menu links, so focus was hard to see even expanded;
  - the new row-click navigation also ran on Ctrl-click and Cmd-click. The browser opened the link in a new tab, and this tab navigated too, which the comment ("so it can be opened in a new tab") did not say;
  - the header comments said only the user's name shrinks at 360 px; the breadcrumb does too.
  - While fixing the first point, the agent's icon links first drew in the browser's link blue. This was seen in the screenshots before the commit.
- How it was caught: review, reviewer round 2 on PR #48 (three should-fixes). The blue icons were caught by the agent's screenshot check.
- Fix: commit c10210e:
  - collapsed, the icon is the link, named by aria-label, and the label is plain text;
  - menu links have a focus ring;
  - a click with Ctrl, Cmd or Shift leaves this tab alone;
  - the comments name the breadcrumb.
- Guard added:
  - tests that the links sit in the visible part collapsed and expanded, with their names, and that Ctrl-click leaves the route;
  - the screenshot run tabs to a collapsed entry and checks focus, the ring and the icon's colour;
  - each failed on a temporary branch with the fix removed. The first colour proof used `color: unset`, which inherits like the fix and proved nothing; it was redone by removing the rule.

## 2026-12-05 Collapsed sidebar with no tooltips, a hard-coded initial, a narrowed theme test
- What happened: in PR [#48](https://github.com/hugohu789-droid/fleetcheck/pull/48), commit 0719b80:
  - the menu entries were put inside Naive UI menu groups. Naive UI shows the collapsed tooltip only for top-level entries (`root: level === 0`), so the collapsed sidebar named no entry, which design-system 4.1 asks for. Collapsed, the only link (the label) is hidden, and the menu had no `update:value` handler, so a click on an icon relied on a hidden link. The collapse test checked only the class and the group labels, and the screenshot run never hovered or clicked a collapsed entry;
  - the collapsed brand showed a hard-coded "F", not text through vue-i18n;
  - the theme menu test, rewritten for the new menu, checked only `theme.preference`, not that the app turned dark, the header icon or the current mark;
  - while fixing the reviewer's sideways-scroll should-fix, the agent's first check compared the document's scroll width. A proof with the header forced to 420 px still passed: Naive UI's layout clips what is too wide, so the document never scrolls.
- How it was caught: review, reviewer round 1 on PR #48 (two must-fixes, two should-fixes). The weak scroll check was caught by the agent's own break proof.
- Fix: commits f19d871, 3aad9ec and 78752dd:
  - collapsed, the entries are top level with dividers between groups, and a click on the row navigates;
  - the initial comes from `t('app.name')`;
  - the theme test checks `isDark`, the icon and `aria-current`;
  - the screenshot run fails when anything visible reaches past the window's right edge.
- Guard added:
  - tests that hover a collapsed entry for its tooltip, click it and check the route, and change the app name in i18n and check the initial; the screenshot run hovers a collapsed entry too;
  - all failed on temporary branches with groups kept while collapsed, the `update:value` handler removed, a hard-coded "F", a fixed theme icon and a 420 px header.

## 2026-12-05 Status tags below 4.5:1 once the theme owned their colours; a proof run on uncommitted work
- What happened: in PR [#47](https://github.com/hugohu789-droid/fleetcheck/pull/47):
  - from commit 9c4839b, the palette's status colours became Naive UI's status colours, but Naive UI's tags kept drawing them on a translucent tint of themselves. Light warning and success tags came to about 4.2 to 4.3:1 (the Mock data tag and the dashboard's API tag). The contrast test checked only the design system's soft pairs, which no tag used;
  - most theme overrides (`tableHeaderColor`, `hoverColor`, `textColor2` and others) had no test, so dropping one left every test green;
  - while fixing these, the agent ran a break-and-revert proof at the same time as the commit chain. The type check failed, so the chain did not commit, and the proof branch's `commit -a` took the uncommitted fix with it. The work was recovered from the reflog, then committed before the proof was run again.
- How it was caught: review, reviewer round 3 on PR #47 (two should-fixes). The proof slip was noticed by the agent from the empty `git status` afterwards.
- Fix: commit 8d51b5f:
  - `Tag` overrides draw status tags in the soft pairs, which the contrast test checks;
  - a test renders an `NTag` and reads its colours;
  - `themeOverrides` and `themeCssVars` are compared key by key for both palettes.
- Guard added:
  - the tests; both failed on a temporary branch with `tableHeaderColor` and the Tag overrides removed;
  - for the proof order, no new rule: CLAUDE.md already says to commit before a proof. The agent now runs the commit and the proof in one sequential command, never in parallel calls.

## 2026-12-05 Contrast test comments that claimed more than the test checks
- What happened: in PR [#47](https://github.com/hugohu789-droid/fleetcheck/pull/47):
  - commit 79691a1 added contrast pairs for "a solid status button or badge" with black text in the dark theme. That holds for `NButton`, but `NBadge` hard-codes white in both themes, and white is below 4.5:1 on the dark status colours. So the test passed for a badge it did not describe. The agent checked Naive UI's base colour, but not the badge's own style;
  - commit 9c4839b said the contrast test covers "every text colour on every background it is drawn on". It left out the raised surface (table headers, row hover, dark popovers) for links and statuses;
  - `theme.ts` said the soft status backgrounds are drawn by tags and alerts, which Naive UI does not do with these overrides.
  - Also, no test tied the palette values to the design-system table, so a typo in a token passed.
- How it was caught: review, reviewer round 2 on PR #47 (two must-fixes, one should-fix).
- Fix: commit 6047c2c:
  - the pairs now cover each text colour on page, surface and raised surface, and solid buttons only;
  - the comments name `NBadge`'s white text as a problem for the I2 badge, and say the soft backgrounds are for `StatusTag` (I2);
  - a test compares both palettes with the design-system table.
- Guard added: the tests. A darker light raised surface failed three new pairs, and a one-digit typo in a dark token failed the table test (both on a temporary branch). Proposed for the next rules PR: a line in `docs/frontend.md` (Tests) saying that a comment on what a test covers names the components it was checked against.

## 2026-12-05 Theme tests that leftovers could pass, and font loading with no test
- What happened: in PR [#47](https://github.com/hugohu789-droid/fleetcheck/pull/47) (commits 9c4839b and 9049a08):
  - the test for the root CSS variables checked light, then dark. Apps mounted by earlier tests in `navigation.spec.ts` were never unmounted and left the light values on `<html>`, so a theme that never switched back to light would still pass. The body-style test worked around the same leaked apps by removing Naive UI's `n-styled` mark;
  - nothing failed if `main.ts` stopped importing the bundled fonts or `theme.css`, because Vitest mounts `App.vue` without `main.ts`;
  - while fixing that, the agent first used `document.fonts.check()`, which is also true when no such font exists; caught before commit.
- How it was caught: review, reviewer round 1 on PR #47 (two should-fixes).
- Fix: commit 79691a1:
  - each test's app is unmounted and the `<html>` and `<body>` styles cleared after every test, and the theme tests switch light, dark and back;
  - `screens.spec.ts` checks that a loaded font face exists for Inter Variable and JetBrains Mono, and the computed `.num`, `.caption` and `h1` styles.
- Guard added: the tests themselves. Each failed on a temporary branch: root variables set only in dark mode; the font and `theme.css` imports removed from `main.ts`. The Playwright check runs with `npm run screenshots` for every front-end PR, not in CI, until E2E tests arrive in I6.

## 2026-12-05 Race-fix test covered one of the two outcomes its comment names
- What happened: in PR [#44](https://github.com/hugohu789-droid/fleetcheck/pull/44) (commit 7ed1744), the comment on `login()` says a stale refresh ends in "a cleared session or the old account's token", but the test covered only the refused refresh (the cleared session).
- How it was caught: review, reviewer round 1 on PR #44 (should-fix).
- Fix: commit fc5b74c adds the successful-refresh case. It asserts that the token after sign-in is the one from the login response. The first test's name now says "already running".
- Guard added: the new test, shown with the first to fail when the wait is removed.
- Round 2 (should-fix): both tests started the stale refresh directly, not through a 401, so the interceptor's session-ended report never ran together with the wait. Commit 2021b9d adds a test that starts it with a real 401. It also rewords the comment to "a refresh already running" and names the window it does not cover. All three tests fail when the wait is removed.

## 2026-12-05 Pushed after a failing test run
- What happened: before pushing PR [#43](https://github.com/hugohu789-droid/fleetcheck/pull/43) (commit e1ab06d, README only), one back-end integration test failed locally (180 of 181). The command printed the exit code but did not stop on it, so the commit and push ran anyway, and the PR description said all tests passed.
- How it was caught: the agent read the output after the push.
- Fix:
  - the PR description was corrected and the mistake noted on the PR;
  - the suite was rerun five times (all 181 passed each time), and CI was green on the same commit;
  - the failing test was not recorded and is not identified; a test that fails about one run in six remains unexplained.
- Guard added: none yet in the repository. From now on, push commands run only after the test commands in the same `&&` chain, and test output is saved to a file so a failure can be named. Proposed: a `scripts/check.sh` that runs every check with `set -e` and saves the logs, used before every push. That is a new tool, so it needs Hugo's OK.

## 2026-12-05 Menu PR: comments naming code that does not exist or does not do it
- What happened: in PR [#42](https://github.com/hugohu789-droid/fleetcheck/pull/42):
  - after the directive registration moved to `appDirectives`, the `v-permission` comment still said `main.ts` gives the check (commit d31cfee);
  - the menu comment named `menuRoutes`, which does not exist; the router uses `menuLeaves` (commit 61a1c79);
  - an empty `v-permission` list hid the element, while an empty list in the menu and the guard means "no permission needed".
- How it was caught: review, reviewer rounds 2 and 3 on PR #42 (one should-fix each; the empty list was a note).
- Fix: commits 62f00e4 and 7f030eb in PR [#42](https://github.com/hugohu789-droid/fleetcheck/pull/42).
- Guard added:
  - a test that an empty `v-permission` list shows the element, shown to fail without the fix;
  - for comments, none beyond review. Proposed for the next rules PR: "When code moves or is renamed, search the comments for the old name."

## 2026-12-05 Menu PR: a fix from another task bundled in, and an untested directive registration
- What happened: in PR [#42](https://github.com/hugohu789-droid/fleetcheck/pull/42) (commit 61a1c79):
  - the sign-in refresh-race fix left open on #41 was added to the menu PR, outside its task line (CLAUDE.md: one requirement per PR; a PR changes only what its task asks for);
  - `main.ts` registered `v-permission` with no test, while a test comment said it built the app "as main.ts builds it";
  - the open-redirect tests had no encoded forms.
- How it was caught: review, reviewer round 1 on PR #42 (one must-fix, two should-fix).
- Fix: commit d31cfee in PR [#42](https://github.com/hugohu789-droid/fleetcheck/pull/42):
  - the race fix moves to its own PR;
  - the directive is registered by an `appDirectives` plugin that `main.ts` and the tests both use;
  - encoded cases are added.
- Guard added: a test that `appDirectives` registers `v-permission` against the auth store, shown to fail when the directive is registered under another name; encoded redirect cases in `redirect.spec.ts`.

## 2026-12-05 Login page: a failed refresh treated as refused, a test that did not test its name, a mock comment that overclaimed
- What happened: in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41) (commit b3b2a68):
  - requests held during a refresh that failed on the network were marked as if the session had ended. They went out with the old token, and their 401s could neither refresh nor end the session;
  - "a 401 while another refresh runs joins it" never produced a 401, so it passed with the join removed;
  - the mock role permissions were a small subset of SystemRoles, while the comment said they were "enough for the menu".
- How it was caught: review, reviewer round 4 on PR #41 (three should-fix, no must-fix).
- Fix: commit 3a346fc in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41):
  - only a refused refresh stops held requests from refreshing;
  - the join test now has its 401 arrive during the restore;
  - the mock copies each role's full list from SystemRoles.
- Guard added: a test with a refresh that fails on the network, and the rewritten join test. Each was shown to fail with its fix removed.

## 2026-12-05 Login page: a restore left a token without a user, a sign-out 401 was trusted, no mock badge on the login page
- What happened: in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41) (commit 58a7fc9):
  - if the session restore got a token but could not load the user, the token stayed: the header showed "Sign in" while requests were still signed;
  - a 401 on sign-out was taken to mean the session had ended, even after the client had refreshed successfully, so the session could be cleared here while the server still held a valid refresh token. The test for it had a live session, so its name said the opposite of its setup;
  - the "Mock data" badge (SPEC 6.3) was only in AdminLayout, not on the login page;
  - the wake-up note test checked before the demo list had loaded, and nothing tested that a typed email survives a slow demo list.
- How it was caught: review, reviewer round 3 on PR #41 (five should-fix, no must-fix).
- Fix: commit 97b814b in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41).
- Guard added: tests for each, each shown to fail with its fix removed:
  - a restore whose user fails leaves no token;
  - sign-out 401 with a refused refresh signs out, and with a successful refresh it keeps the session;
  - the badge shows on the login page in mock mode;
  - the wake-up note is checked after the list loads;
  - a typed email is kept.

## 2026-12-05 Login page: a failed sign-out was hidden, and the session restore refreshed on its own
- What happened: in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41) (commit f5704f8):
  - when the sign-out call failed, the page cleared the session anyway. The server had not revoked the refresh token, so the next visit signed the visitor straight back in, and nothing said so;
  - the session restore at page load refreshed outside the shared refresh, so a 401 during it could use the cookie a second time;
  - requests held during a refused refresh went out with no token and could start another refresh.
- How it was caught: review, reviewer round 2 on PR #41 (one must-fix, two should-fix). While fixing the third, the login page tests caught a regression: cancelling held requests also cancelled the anonymous demo list at page load.
- Fix: commit 991c379 in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41):
  - a failed sign-out keeps the session and shows an error; a 401 means it had already ended;
  - the restore goes through `refreshOnce`;
  - held requests after a refused refresh go out without a token and do not refresh again.
- Guard added: tests for each, each shown to fail with its fix removed:
  - sign-out with a server or network failure keeps the session (store and page);
  - a request during the restore causes one refresh;
  - a refused refresh with waiting requests: one refresh, one session end.

## 2026-12-04 Login page: no client rules, a test weaker than its name, a sign-in race, a header too wide
- What happened: in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41) (commit 1ea1cc6):
  - the login form had no client rules (docs/frontend.md, Forms), so an empty form was sent;
  - "shows the server field errors under their inputs" only checked the page text, so it passed with the errors at the top of the form;
  - the page fetched the demo list itself instead of through a composable;
  - the session restore at page load could finish after a sign-in and undo it (its 401 signed the visitor out);
  - requests started during a refresh still went out with the old token;
  - at 360 px the signed-in header was wider than the screen.
- How it was caught: review, reviewer round 1 on PR #41 (three must-fix, six should-fix). The header width was confirmed in a browser at 360 px.
- Fix: PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41):
  - form rules that mirror `LoginRequestValidator`;
  - the shared `useForm` and `useDemoAccounts` composables;
  - sign-in waits for a running restore;
  - new requests wait for a running refresh, and a 401 sent with a replaced token is retried without another refresh;
  - on a phone the header shows the name instead of the brand, and only the name shrinks.
- Guard added: tests for each:
  - an empty or too-long form sends nothing;
  - the field error is inside the email item and not in the top alert;
  - a slow restore does not undo a sign-in;
  - a request started during a refresh waits for it;
  - unreachable server;
  - the session ending opens the login page;
  - sign-out ends the server session.

  Each fails with its fix removed. The header width is checked by hand at 360 px; no automated layout test exists yet (Playwright is not set up).

## 2026-12-04 Login page test asserted before the response it was about had arrived
- What happened: in PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41) (commit 1ea1cc6), the test "outside demo mode shows neither the demo accounts nor the wake-up note" checked the page right after mounting. The wake-up note shows while the demo list loads, so the test passed only when the mocked 404 arrived before the check. It passed locally and failed in CI. "Offers a retry when the demo accounts cannot be loaded" had the same race.
- How it was caught: CI, the frontend job on #41.
- Fix: PR [#41](https://github.com/hugohu789-droid/fleetcheck/pull/41): both tests wait with `vi.waitFor` for the state they check.
- Guard added: none automatic. CLAUDE.md already says a test waits for a readiness check, not a fixed time; this was the opposite mistake: not waiting at all for an asynchronous result.

## 2026-12-04 Demo delete rule claimed to be inherited, but nothing enforced it
- What happened: in PR [#37](https://github.com/hugohu789-droid/fleetcheck/pull/37) (commit 13553d1), the task asked that demo accounts be unable to delete organisations or users, "enforced in Domain, so the delete endpoints added later inherit it". The change added `DemoAccountRules.EnsureMayDelete`, but nothing called it, and its comment and the README said later delete operations would inherit the rule. A delete written later that forgot the call would have let anyone with the public demo password empty the demo. In the same commit, `DemoSeeder` used the null-forgiving operator with no comment (docs/backend.md, Nullability), and `ASecondStartWritesNothingMore` passed with the "already seeded" check removed, because a failed second seed rolls back to the same counts.
- How it was caught: review, reviewer round 1 on PR #37 (two must-fix, one should-fix).
- Fix: PR [#37](https://github.com/hugohu789-droid/fleetcheck/pull/37): `DemoDeleteInterceptor` applies the rule on every save that deletes an organisation or a user, async and sync; the comment says why the value is not null; the second-start test checks the seeder logged the skip and no warning or error.
- Guard added: `DemoDeleteTests` (an Org Admin and an Org User, the Super Admin with and without an organisation scope, deleting an organisation, an organisation user and a platform user, the synchronous save; a non-demo account and no signed-in user may delete); each guard fails when removed. Round 2 found the first version of these tests deleted no platform user, so dropping `PlatformUser` from the check failed nothing; the test was added in the same PR. Proposed `CLAUDE.md` line, under Code style: "A comment or doc that says later code inherits a rule names the code that enforces it, and a test shows it; a helper nobody calls is not enforcement."

## 2026-12-04 Racy test capture, and a push made while a local test had failed
- What happened: in PR [#35](https://github.com/hugohu789-droid/fleetcheck/pull/35), the forwarded-header tests read the request in a middleware after `await next`. TestServer's `SendAsync` can return once the response is written, before that code runs, so a test could read nothing. `EveryPrivateRangeCountsAsOurProxy("::1")` failed once in a full local run. That run's output was piped through `grep` in a command chained with `&&` to `git push`, so the failure did not stop the push (commit da5d80e).
- How it was caught: the failed test was in the output, read after the push; three more full runs passed, and the cause was found by reading the capture code.
- Fix: commit [67e6e01](https://github.com/hugohu789-droid/fleetcheck/commit/67e6e01) (PR #35): the tests capture in `Response.OnStarting`, which runs before the response is sent and after the API's middleware.
- Guard added: none automatic. The test command's own exit code is now checked before a push, not a piped `grep`. Proposed `CLAUDE.md` line, under How to work on a task: "Push only after the test command itself exits 0; output filtered through a pipe can hide a failure."

## 2026-12-04 Platform behaviour relied on for security without a citation; trusted ranges untested
- What happened: in PR [#35](https://github.com/hugohu789-droid/fleetcheck/pull/35), the Nginx and Bicep comments stated how the Container Apps ingress handles `X-Forwarded-For` and `X-Forwarded-Proto` (append the client address on the right; overwrite the scheme), and the client-IP guarantee in Azure rests on that, but no source was cited in the repository. The API's trusted private ranges were tested with a 10.x peer only, so removing any other range, including 100.64.0.0/10 (likely Azure's own), left every test green. The README also said a private address "means Nginx", while the API's peer in Azure is the internal ingress and any app in the environment has one.
- How it was caught: review, reviewer round 1 on PR #35 (one must-fix, two should-fix).
- Fix: PR [#35](https://github.com/hugohu789-droid/fleetcheck/pull/35): the documentation is quoted with URL and date in the Nginx and Bicep comments and the README; a theory covers one peer in every trusted range and an IPv4-mapped IPv6 peer; README reworded.
- Guard added: `EveryPrivateRangeCountsAsOurProxy`; it fails with any range removed. Proposed `CLAUDE.md` line, under Code style: "A security property that rests on how a hosting platform or proxy behaves cites the documentation (URL and date checked) next to the config that relies on it, as rules cite their source."

## 2026-12-04 Cleanup claimed to survive a database that is down, untested and false
- What happened: in PR [#34](https://github.com/hugohu789-droid/fleetcheck/pull/34), after round 1, the cleanup caught only `DbException` and `DbUpdateException`, but an unreachable database surfaces as an `InvalidOperationException` (Npgsql's execution strategy wraps the transient error) and a missing connection string as a plain `InvalidOperationException`. The job runs at every start and catches nothing, so either would have stopped the API, while the comment said the API stays up. The retry after a lost save also had no limit, and nothing tested that `Jobs:Enabled=false` keeps the job from running.
- How it was caught: review, reviewer round 2 on PR #34 (one must-fix, two should-fix); confirmed by the new tests failing before the fix.
- Fix: PR [#34](https://github.com/hugohu789-droid/fleetcheck/pull/34): a missing connection string is checked first; the transient wrapper counts as a database error; ten lost saves in a row end the step.
- Guard added: `ARunWithTheDatabaseUnreachableReturnsWithoutThrowing` (unreachable host, no connection string), `AnOrganisationWhoseRowsKeepChangingIsGivenUpAfterTenTriesAndTheRunGoesOn` (with a timeout so a regression fails instead of hanging), `TheJobDoesNotRunWhenJobsAreDisabled`; each fails with its fix removed.

## 2026-12-04 Cleanup job: options not validated at start-up, error paths untested, EF types in Api
- What happened: in PR [#34](https://github.com/hugohu789-droid/fleetcheck/pull/34):
  - `JobOptions` was bound without `ValidateOnStart`, against docs/backend.md, so a bad `Jobs__Enabled` failed inside the background job instead of at start-up;
  - the job in Api caught EF Core's `DbUpdateException`, tying the API's scheduling code to persistence;
  - the two error paths (database down, a batch row changed before saving) had no test, so removing either catch left every test green;
  - one database error stopped the whole run, so the other organisations waited a day.
  The first version of the new concurrency test then touched the first row of any organisation in the class's shared database, so it still passed with the catch removed.
- How it was caught: review, reviewer round 1 on PR #34 (one must-fix, two should-fix, one note); the concurrency test by its break-and-revert proof.
- Fix: PR [#34](https://github.com/hugohu789-droid/fleetcheck/pull/34): `ValidateOnStart`; database errors are caught in `RefreshTokenCleanup.RunAsync` per step (organisation list, each organisation, platform), so the job catches nothing; the touch is limited to one organisation.
- Guard added: `AJobsSettingThatIsNotABooleanStopsTheApiAtStartUp`, `AnOrganisationWhoseDeleteFailsDoesNotStopTheOthersOrThePlatform`, `ABatchWhoseRowChangesBeforeItSavesIsLoadedAgainAndDeleted` and `ARunOnADatabaseWithNoTablesYetReturnsWithoutThrowing`; each fails with its fix removed.

## 2026-12-04 Job test depended on when the hosted service's first run happened
- What happened: on the branch of PR [#34](https://github.com/hugohu789-droid/fleetcheck/pull/34), before it was opened, `TheJobRunsOnceADayWhenJobsAreEnabled` started the hosted job, wrote rows relative to "now", then advanced the fake clock a day at a time until the rows were cleaned. The job runs on its own thread, so its start-up run could come before or after the rows were written, or after the clock had moved. The test passed alone and failed in the full suite. The first rewrite passed with the daily timer broken, because a late start-up run looked like a daily one.
- How it was caught: the full local test run, then a break-and-revert proof of the rewrite.
- Fix: PR [#34](https://github.com/hugohu789-droid/fleetcheck/pull/34): the job test counts runs with a stand-in cleanup and waits for each run before advancing the clock; what a run deletes is tested by calling the cleanup directly.
- Guard added: the test now fails with the job running only at start, every hour instead of every day, or without the start-up run. (An extra run that comes some time after the expected one is not caught: that would need a fixed wait.) Proposed `CLAUDE.md` line, under How to work on a task: "A test of a background job waits for each run to finish before moving a fake clock on, and is proved against a job that runs only at start, on the wrong interval, and not at start."

## 2026-12-04 New type inserted between another type's XML doc and its declaration
- What happened: in PR [#33](https://github.com/hugohu789-droid/fleetcheck/pull/33), `RotationResult` was inserted between `RefreshTokenMatch`'s `<summary>`/`<param>` and the `RefreshTokenMatch` record. `RotationResult` carried two summaries and a param it does not have, and `RefreshTokenMatch` lost its SPEC 7.1 rule 2 note. The compiler did not catch it because documentation files are not generated.
- How it was caught: review, reviewer round 1 on PR #33 (must-fix).
- Fix: squash commit [37e051c](https://github.com/hugohu789-droid/fleetcheck/commit/37e051c).
- Guard added: none automatic. Turning on `GenerateDocumentationFile` would make the compiler flag a misplaced or mismatched `<param>` (CS1572), but it also needs docs on every public member or suppressing CS1591; proposed as a separate change for Hugo rather than made here.

## 2026-12-04 Session lifetime enforced only through the expiry of tokens this version issues
- What happened: in PR [#31](https://github.com/hugohu789-droid/fleetcheck/pull/31), the 30-day session was enforced only by capping each new token's `expires_at`. Tokens issued before the migration, and tokens the previous version writes during the deploy, keep a plain 7-day expiry. So a family older than 23 days at deploy time could refresh after day 30: both expiry checks passed, and the response was 200 with an already-expired cookie. The Domain remarks and the README said no session outlives 30 days. This was the second round on the same rule: round 1 had found the start-time fallback wrong, and the fix did not ask what else old rows break.
- How it was caught: review, reviewer round 2 on PR #31 (two must-fix).
- Fix: PR [#31](https://github.com/hugohu789-droid/fleetcheck/pull/31), squash commit [6aaa8ee](https://github.com/hugohu789-droid/fleetcheck/commit/6aaa8ee): rotation checks `RefreshTokenBase.SessionHasEnded` and refuses with 401; Domain cannot build a token after its session end; the migration caps existing expiries at family start plus 30 days.
- Guard added: `ATokenWhoseExpiryPassesTheSessionEndIsRefusedAfterDay30`, `ATokenWithNoFamilyStartWhoseExpiryPassesTheSessionEndIsRefusedAfterDay30`, `NoTokenCanBeIssuedOnceTheSessionHasEnded`, and the cap assertions in `RefreshTokenFamilyStartMigrationTests`; each fails with its fix removed. Proposed `CLAUDE.md` line, under Data and migrations: "When a rule is enforced through a value stored on new rows, check every row written before the change (and by the previous version during the deploy) against the same rule, and test those rows."

## 2026-12-04 Session lifetime fallback counted a rotated token from its own issue time
- What happened: in PR [#31](https://github.com/hugohu789-droid/fleetcheck/pull/31) (commit [ebd5103](https://github.com/hugohu789-droid/fleetcheck/commit/ebd5103)), a token stored without `family_started_at` counted its family from its own issue time (`FamilyStart => FamilyStartedAt ?? ExpiresAt - Lifetime`). Those tokens are written by the previous version during the deploy, and a rotated one was issued after the family's sign-in, so its family could last more than 30 days (FR-A2). The test for the fallback nulled only a sign-in token, where the two times are equal, so it passed with the defect. The comments claimed no token could outlive the session.
- How it was caught: review, reviewer round 1 on PR #31 (must-fix).
- Fix: commit [a26632f](https://github.com/hugohu789-droid/fleetcheck/commit/a26632f): rotation takes the family's earliest stored start, or its first token's creation time, the same rule as the migration.
- Guard added: `ARotatedTokenStoredWithoutAFamilyStartStillCountsFromTheSignIn` and `AFamilyWithNoStoredStartCountsFromItsFirstTokensCreation`. With the old fallback back on a temporary branch, both fail.

## 2026-12-04 Branch deleted without checking that its PR was merged
- What happened: after being told #29 was merged, the agent ran the after-merge steps (`CLAUDE.md`, Merging) without checking the PR's state. It deleted `i1/refresh-token` locally and on GitHub. PR [#29](https://github.com/hugohu789-droid/fleetcheck/pull/29) was in fact closed and not merged (`mergedAt` null). GitHub records the close and the branch deletion one second apart, so the deletion may itself have closed the PR. Nothing reached `main`.
- How it was caught: by the agent, right after. `main` had no #29 commit after the pull, and `gh pr view 29` showed `CLOSED` with no merge commit.
- Fix: the branch was pushed again from its last commit (`bae623a`), and #29 was reopened with the same head.
- Guard added: none yet. Proposed `CLAUDE.md` line, under Merging, "After merging": "Before deleting the branch, check that `gh pr view <n> --json state` says `MERGED` and that `main` contains the merge commit."
## 2026-12-04 Reuse detection could lose a race with a rotation; logout's hash condition untested
- What happened: in PR [#29](https://github.com/hugohu789-droid/fleetcheck/pull/29) (commit [b1778a4](https://github.com/hugohu789-droid/fleetcheck/commit/b1778a4)), `RevokeFamilyAsync` and `RevokeAllAsync` loaded the unrevoked tokens with their `xmin` and saved once. A rotation committing between that load and save made the save throw `DbUpdateConcurrencyException`, which nothing caught: the request got a 500, the family was not revoked, and the rotation's successor stayed valid. A thief refreshing the stolen family in a loop could make reuse detection fail. The agent had guarded `RotateAsync` against the same race but not the revocations. Separately, every logout test gave the user one token, so removing the hash condition from logout's query passed all tests, and the disabled-account tests read only the disabled user's rows, so dropping the user condition from revoke-all passed too. Two null-forgiving operators had no comment (`docs/backend.md`, Nullability).
- How it was caught: review, reviewer round 2 on PR #29 (three must-fix, two should-fix).
- Fix: commit [afce7f6](https://github.com/hugohu789-droid/fleetcheck/commit/afce7f6): every revocation reloads and saves again after a conflict (at most 10 attempts), which also picks up the successor a concurrent rotation issued; logout uses the same path.
- Guard added: `AReuseThatRacesARotationStillRevokesTheWholeFamily` (an interceptor runs a real rotation to completion between the family's load and its save), `LogoutRevokesOnlyThePresentedTokenOf...SignedInTwice` for an organisation user and the Super Admin, and the disabled-account tests now check that another user's tokens stay valid. Each was proved by breaking its code on a temporary branch (no retry, no hash condition in each logout branch, no user condition in each revoke-all branch). Proposed `CLAUDE.md` line, under "How to work on a task": "When code handles a concurrency conflict in one write path, check every other write path to the same rows for the same conflict."

## 2026-12-04 Refresh token remarks claimed a scope logout does not open; three branches untested
- What happened: in PR [#29](https://github.com/hugohu789-droid/fleetcheck/pull/29) (commit [b1778a4](https://github.com/hugohu789-droid/fleetcheck/commit/b1778a4)), the remarks on `Infrastructure/Auth/RefreshTokens` said every method runs inside `TenantScope.For` the token's organisation. `RevokeOwnAsync` (logout) opens no scope; it relies on the caller's own tenant filter and user ID. A reader trusting the comment could change logout's query and believe the scope still protected it. The same PR also left three branches with no test that would fail if they broke: the Super Admin side of `RevokeFamilyAsync` and `RevokeAllAsync` (the platform table), and the `DbUpdateConcurrencyException` catch in `RotateAsync`, which only a real race could reach. The expiry tests used a clock with sub-second ticks and checked only the HTTP status, so they could not tell refusal as expired from refusal as reuse.
- How it was caught: review, reviewer round 1 on PR #29 (the remarks as must-fix; the untested branches and the expiry boundary as should-fix).
- Fix: commit [7174b57](https://github.com/hugohu789-droid/fleetcheck/commit/7174b57): the remarks say which methods open a scope and why logout needs none; `RotateAsync` uses the Domain rule `IsUsableAt`; new tests for Super Admin reuse detection and a disabled Super Admin (checking stored rows), a deterministic race test (an interceptor changes the row from another connection just before the save), and expiry tests on a whole-second clock that check the family is not revoked at expiry and that a token one microsecond before expiry still works.
- Guard added: those tests. Each was proved by breaking its branch on a temporary branch (platform family predicate, platform revoke-all predicate, the concurrency catch, `>=` changed to `>`, expiry one microsecond early); each break failed exactly its test.

## 2026-12-04 The test client's cookie jar resent the newest refresh token
- What happened: in the refresh token task (branch `i1/refresh-token`, commit [b1778a4](https://github.com/hugohu789-droid/fleetcheck/commit/b1778a4)), the refresh tests sent the refresh cookie by hand but used the default `WebApplicationFactory` client, which keeps its own cookie jar. With the cookie's Secure flag on, the jar never sends it over the test's plain HTTP, so the tests passed. With the flag off, the jar stored each new token and sent it as well as the one the test chose, so `UsingARotatedTokenAgainRevokesTheWholeFamilyButNotOtherSignIns` sent the current token alongside the stolen one, got 200 and failed; a test checking that an old token is refused could pass for the wrong reason if the jar's token were the refused one.
- How it was caught: a break-and-revert proof (cookie Secure flag turned off) failed a test it should not have touched; reproduced on the real code before the first push.
- Fix: commit [2bbe003](https://github.com/hugohu789-droid/fleetcheck/commit/2bbe003): the refresh tests create their clients with `HandleCookies = false` (`RefreshCookie.NoCookieJar`), so each request carries exactly the token the test chose. With the jar off, turning Secure off fails only the cookie-flag test.
- Guard added: none new; the proof did its job. Proposed `CLAUDE.md` line for Hugo, under "How to work on a task": "A test that sends a cookie, header or token by hand uses a client that adds none of its own (`HandleCookies = false`), so it tests exactly what it sends."

## 2026-12-04 Login shipped without a cross-tenant test
- What happened: in PR [#26](https://github.com/hugohu789-droid/fleetcheck/pull/26) (commit [6721eed](https://github.com/hugohu789-droid/fleetcheck/commit/6721eed)), `POST /api/auth/login` reads tenant data (it finds a user across organisations, then reads their roles inside that organisation) but had no test in `Integration.Tests/TenantIsolation`, which `CLAUDE.md` requires for every such endpoint. Every login test signed in organisation A's users or the Super Admin. In the same PR the timing equaliser (the real `PasswordVerifier` hashes even when no account matches) was tested only through a stand-in verifier, so removing it from the real one would have passed.
- How it was caught: the reviewer subagent, round 3 on #26 (must-fix for the cross-tenant test; should-fix for the verifier).
- Fix: commit [f9df516](https://github.com/hugohu789-droid/fleetcheck/commit/f9df516): `TenantIsolation/LoginTenantTests` signs in B's user with A's tenant ID in the body and the query string and checks the token names B with B's permissions; `PasswordVerifier` takes its hasher from DI and `LoginTests` checks with a recording hasher that a miss still hashes. Both proved: taking the tenant from the query string, and returning early on a missing hash, each fail a test.
- Guard added: none new; the `CLAUDE.md` rule already existed and the reviewer's check 4 caught it. Proposed `CLAUDE.md` line for Hugo, under "Tenant isolation": "An endpoint that finds records across organisations before it knows the tenant (sign-in, webhooks by API key) still needs a cross-tenant test: it must show the tenant comes from the record found, never from the request."

## 2026-12-04 Comment left stale when a second filter-bypass type was added
- What happened: commit [834a04b](https://github.com/hugohu789-droid/fleetcheck/commit/834a04b) in PR [#26](https://github.com/hugohu789-droid/fleetcheck/pull/26) added `SignInLookup` as a second place allowed to call `IgnoreQueryFilters()` and updated SPEC, `CLAUDE.md`, the docs and `IPlatformQuery`, but `PlatformQuery`'s own comment still said it was the only place.
- How it was caught: the reviewer subagent, round 3 on #26 (must-fix: a comment that claims more than the code does).
- Fix: commit [f9df516](https://github.com/hugohu789-droid/fleetcheck/commit/f9df516): the comment names `SignInLookup`.
- Guard added: none new; the reviewer's check 5 caught it. When a rule changes, search the code for the old wording (here "only place") as well as the docs.

## 2026-12-04 Anonymous sign-in used the Super Admin cross-tenant query
- What happened: in PR [#26](https://github.com/hugohu789-droid/fleetcheck/pull/26) (commit [6721eed](https://github.com/hugohu789-droid/fleetcheck/commit/6721eed)), `UserAccounts` found accounts for sign-in through `IPlatformQuery`, whose contract (SPEC 7.1 rule 2, its own doc comment) limits it to Super Admin features behind a Super Admin policy. The login endpoint is anonymous. A comment cited SPEC 7.1 rule 2 as if it allowed this. The architecture test passed because it only checked where `IgnoreQueryFilters()` is called, not who calls `PlatformQuery`.
- How it was caught: the reviewer subagent, round 2 on #26 (must-fix).
- Fix: commit [834a04b](https://github.com/hugohu789-droid/fleetcheck/commit/834a04b): a separate `SignInLookup` that returns only ID, organisation, password hash and status; SPEC 7.1 rule 2, `CLAUDE.md` and `docs/database.md` name it as the second place allowed to switch off the tenant filter (Hugo's decision).
- Guard added: `Architecture.Tests/PlatformQueryCallerTests` (commit [f9df516](https://github.com/hugohu789-droid/fleetcheck/commit/f9df516)): only Application handlers may take `IPlatformQuery`, and only controller actions with a permission policy no organisation role has may reach them, so an anonymous endpoint using it fails. `QueryFilterTests` names both types allowed to call `IgnoreQueryFilters()` by full name and fails a stale entry; `CLAUDE.md` says what each may do. (The first version of this entry listed only `QueryFilterTests`, which does not check who calls `PlatformQuery`; reviewer round 3 caught the overstated guard.)

## 2026-12-04 Comments claimed checks that do not exist
- What happened: comments and docs said that an email used in both `app_user` and `platform_user` "is refused by the code that creates users". No code creates users yet. The claim first appeared in `docs/database.md` and the `PlatformUser` configuration in PR [#24](https://github.com/hugohu789-droid/fleetcheck/pull/24), and was repeated in `AppUser` and `UserAccounts` in PR [#26](https://github.com/hugohu789-droid/fleetcheck/pull/26) (commit [6721eed](https://github.com/hugohu789-droid/fleetcheck/commit/6721eed)). In the same commit, `JwtOptions` said the refresh token renews the access token; the refresh token is a later task. The branch that refuses sign-in for an email found in both tables, the only real guard, had no test. Neither did the rule that the password is hashed even when no account matches (the timing equaliser).
- How it was caught: the reviewer subagent, round 1 on #26 (must-fix: claims in comments that the code does not back; should-fix: the two untested branches).
- Fix: PR [#26](https://github.com/hugohu789-droid/fleetcheck/pull/26), second commit: the comments and `docs/database.md` say the check must come with user creation (FR-U1) and that sign-in refuses a shared email until then. New tests in `Integration.Tests/Auth/LoginTests`: `AnEmailFoundInBothAnOrganisationAndThePlatformIsRefused`, `ThePasswordIsCheckedEvenWhenNoAccountMatchesOrTheAccountIsDisabled` and `WithNoAccountThePasswordVerifierRefusesWhateverThePassword`.
- Guard added: the reviewer's check 5 ("comments and docs that claim more than the code does") and check 4 (would a test fail), run on every PR (`CLAUDE.md`, How to work on a task).

## 2026-12-04 A scripted edit lost a line break in the deploy workflow
- What happened: in PR [#26](https://github.com/hugohu789-droid/fleetcheck/pull/26) (commit [6721eed](https://github.com/hugohu789-droid/fleetcheck/commit/6721eed)), the agent edited `.github/workflows/main.yml` with a Python script inside a shell heredoc. The heredoc layer ate the backslash-newline in the replacement text, so `jwtSigningKey="$JWT_SIGNING_KEY"` ended up on the same line as `databaseConnectionString=...`, after a run of spaces. Bash still passed both parameters, so CI and the local checks stayed green, but the line was easy to misread and to break in a later edit.
- How it was caught: the reviewer subagent, round 1 on #26 (should-fix).
- Fix: PR [#26](https://github.com/hugohu789-droid/fleetcheck/pull/26), second commit: the parameter is on its own continuation line again, edited with the Edit tool.
- Guard added: none in the repository. The agent now uses the Edit tool, not scripts in heredocs, for any edit whose text contains backslashes.

## 2026-12-03 A break-and-revert proof undid the uncommitted fix
- What happened: while proving the checks in PR [#23](https://github.com/hugohu789-droid/fleetcheck/pull/23), before its first commit [a93e3f4](https://github.com/hugohu789-droid/fleetcheck/commit/a93e3f4), the agent removed the new `IsConcurrencyToken()` line from `FleetCheckDbContext.cs` to show the forged-update test fails, then reverted the break with `git checkout -- FleetCheckDbContext.cs`. The fix was not committed yet, so the checkout reset the file to `main` and deleted the fix along with the break. In the earlier proofs for #22 the same `git checkout` was safe only because the work had been committed first.
- How it was caught: by the agent, in the next proof step. The model test failed with the convention supposedly in place, and `git status` showed the file unchanged. The agent restored the file from a copy taken before the proof and re-ran the check before committing, so the loss never reached a commit. The agent mentioned it in its report but did not log it; Hugo asked for this entry in review.
- Fix: the file was restored from the copy; the fix is in commit [a93e3f4](https://github.com/hugohu789-droid/fleetcheck/commit/a93e3f4).
- Guard added: `CLAUDE.md`, under "How to work on a task": "Before a break-and-revert proof, commit the fix, or make the break in a stash or a temporary branch; never break and revert by editing the working tree back and forth."

## 2026-12-03 Forged update could overwrite another organisation's row
- What happened: PR [#22](https://github.com/hugohu789-droid/fleetcheck/pull/22) (commit [8facce8](https://github.com/hugohu789-droid/fleetcheck/commit/8facce8)) added `TenantOwnershipInterceptor`, whose comment said it stops an entity built from another organisation's ID and attached as modified. It only checked the `TenantId` of the entity in memory. An entity carrying the current tenant's ID, another organisation's row ID and that row's current `xmin` passed the check, and the UPDATE (`WHERE id = @id AND xmin = @xmin`) overwrote the other organisation's row. The tests in #22 used a forged entity without the current tenant's ID, which the interceptor did catch. With the current tenant's ID and no row version, the `xmin` check alone refused it, by chance. `xmin` values are transaction IDs and can be guessed, and an update request that sends the row version back for optimistic concurrency would supply one.
- How it was caught: review. Hugo asked for a test of a forged entity with tenant A's ID and tenant B's row ID. The agent added a second case with B's current `xmin`, and it failed: the save succeeded and B's row was changed.
- Fix: PR [#23](https://github.com/hugohu789-droid/fleetcheck/pull/23): `tenant_id` is a concurrency token on every tenant-owned entity, so every UPDATE and DELETE also matches `tenant_id = <current tenant>` and the database refuses another organisation's row.
- Guard added: `Integration.Tests/TenantIsolation/TenantFilterTests` (`AForgedUpdateCarryingTheCurrentTenantsIdFailsAndLeavesTheRowUnchanged` and `AForgedUpdateWithTheRowsCurrentRowVersionFailsAndLeavesTheRowUnchanged`), and the model test `EveryTenantOwnedEntityMatchesTenantIdOnUpdateAndDelete` in `Architecture.Tests`. Added to `CLAUDE.md`, under Tenant isolation (PR [#23](https://github.com/hugohu789-droid/fleetcheck/pull/23)): "A cross-tenant test forges the strongest request it can: the current tenant's own ID, the other tenant's record ID and that record's real row version, not only the obvious attack."

## 2026-12-03 Flaky Compose smoke test: startup race
- What happened: the `images` job added in PR [#11](https://github.com/hugohu789-droid/fleetcheck/pull/11) (commit [328035a](https://github.com/hugohu789-droid/fleetcheck/commit/328035af5bb44964a029861dcb87d6a1aafbb653)) started the stack with `docker compose up --wait`, but only `postgres` had a healthcheck. For `api` and `web`, `--wait` returned as soon as the containers started, and the smoke test's first `curl` could reach Nginx while it was still writing its config from the template. Its `--retry-connrefused` does not retry a reset connection. The PR runs passed by luck.
- How it was caught: CI, the first run of the main pipeline after PR [#13](https://github.com/hugohu789-droid/fleetcheck/pull/13) ([run](https://github.com/hugohu789-droid/fleetcheck/actions/runs/47051757659)): `checks / images`, step "Smoke test through Nginx", `curl: (56) Recv failure: Connection reset by peer`, 0.5 s after `--wait` reported the stack healthy.
- Fix: commit [8a74107](https://github.com/hugohu789-droid/fleetcheck/commit/8a74107100d35af126c0e7e43d11938fd2e2f525): a healthcheck on `web` that calls `/api/health` through Nginx (so it also covers the API, whose chiseled image cannot be probed from inside), and `--retry-all-errors` on the first `curl`. No sleep added.
- Guard added: `docker compose up --wait` now waits for a request through the whole stack to work. Checked by cold-starting the stack five times with a first `curl` that has no retries (all answered), and by pointing Nginx at a dead API port (`--wait` fails). Added to `CLAUDE.md`, under "How to work on a task": "A test that waits for a service waits for a readiness check (a healthcheck, `--wait`, a retry on every error), never for a fixed sleep or for the container merely having started."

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
