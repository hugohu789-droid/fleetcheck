# How I work with AI coding agents

This is a personal portfolio project, still in development. I am building it with Claude Code. I write the specification and the rules, the agent writes most of the code, and I decide what gets merged. This page explains how that works, how I check the agent's output, and what I have changed after things went wrong.

## What I ask the agent to do

1. **I write the specification first.** [`SPEC.md`](../SPEC.md) says what the app does, who can do what, and how data from one organisation is kept away from another. A friend reviewed it with me over several versions. I cut the first release down to one demo story, so the agent has a small, clear target.
2. **I write the rules for the agent.** [`CLAUDE.md`](../CLAUDE.md) says how to work: layers, tenant isolation, dates, tests, what the agent may merge and what it must leave to me. Coding standards are in [`docs/backend.md`](backend.md), [`docs/frontend.md`](frontend.md), [`docs/database.md`](database.md) and [`docs/design-system.md`](design-system.md).
3. **I give it one small task at a time.** Each task is one line in [`docs/iterations.md`](iterations.md), with the SPEC requirement IDs it must meet. One task is one pull request.
4. **The agent writes the tests first**, from the SPEC text, then the smallest change that makes them pass.

## How I check the output

- **Rules become checks wherever possible.** A rule that only lives in a document will be broken sooner or later. So the important ones are tests: architecture tests for the layers and for the only two places allowed to switch off the tenant filter, a banned-API list for raw SQL and bulk updates, ESLint rules for the front end, and model tests for the database.
- **Key checks are broken once on purpose.** For an important new check, the agent breaks the code it protects (on a stash or a temporary branch) and shows that the check fails. A test that cannot fail proves nothing.
- **Four CI checks must pass before anything merges.** Nobody can skip them, me included.
- **A separate reviewer agent checks each pull request.** It starts with a fresh context and is not told how the code was written ([`.claude/agents/reviewer.md`](../.claude/agents/reviewer.md)). It reads the change as an attacker from another organisation would, and for each test it asks one question: would this test fail if the code were wrong?
- **I merge the risky changes myself.** The agent may merge ordinary pull requests once CI is green and the reviewer has no must-fix findings. Changes to the rules, infrastructure, secrets, new packages, and migrations that change or delete existing data wait for me.
- **Every agent mistake is written down.** [`docs/agent-log.md`](agent-log.md) records each one: what happened, how it was caught, the fix, and the guard added so it does not come back.

## Two things that went wrong

**A green test suite that still let one organisation change another's data.** Early on, the agent added a check that stopped a forged update to another organisation's record. Its tests passed. I asked for a harder test: what if the request carries our own organisation ID, the other organisation's record ID and that record's real version number? The agent wrote it, and it failed: the update went through. The fix was to include the organisation ID in the WHERE clause of every UPDATE and DELETE on tenant-owned tables. Since then, the rule is that a cross-tenant test sends the strongest forged request it can, not only the obvious one.

**Reviews that did not finish.** The change-password pull request took seven review rounds. Another took nine. The reviewer was doing its job, and it found real problems, such as two code paths that took database locks in opposite orders. But when I looked at the rounds, I found the process was the problem:

- every round reviewed the whole change again, so a fresh look always found something new;
- decisions about locks and their order were being made during review, so each fix brought new code to review;
- small things, such as the wording of a comment, blocked the merge the same way a security hole did;
- one pull request held several behaviours that could each have been reviewed on their own.

On 6 December I changed the rules ([PR #54](https://github.com/hugohu789-droid/fleetcheck/pull/54)):

- tasks that touch concurrency, security or data migrations start with a written design (what is locked, in which order, what happens on each failure), and the reviewer checks the design before any code is written;
- from round 2, the reviewer checks only the new commits and whether the earlier findings are fixed;
- only security holes, behaviour that differs from the SPEC, failing checks, data loss and weak security tests block a merge; everything else goes on a follow-up list;
- one behaviour per pull request;
- after three rounds with a blocking finding left, the agent stops and asks me.

It is too early to say how well this works. I now record the review rounds for every pull request in [`docs/iterations.md`](iterations.md), so the numbers will show it.

## More cases, from the log

Each is recorded in [`docs/agent-log.md`](agent-log.md), with its pull request.

| What the agent got wrong | How it was found | What stops it now |
|---|---|---|
| Two pull requests, each green alone, broke `main` together: one deleted a demo organisation's vehicles, the other added to-dos that refer to vehicles ([#113](https://github.com/hugohu789-droid/fleetcheck/pull/113), [#115](https://github.com/hugohu789-droid/fleetcheck/pull/115)) | The checks that run again after a merge. They also stopped the deploy | The demo reseed tests fail when a new table refers to vehicles ([#116](https://github.com/hugohu789-droid/fleetcheck/pull/116)) |
| A new Org Admin kept full access on a temporary password that the Super Admin had seen. The agent had noted the gap as a known issue instead of asking ([#121](https://github.com/hugohu789-droid/fleetcheck/pull/121)) | The separate reviewer agent, as a must-fix | I chose to have it built in the same pull request. The API now refuses such an account everywhere but the pages that let it change its password, with tests |
| A vehicle sent without a year answered with a server error, because a condition switched off the "required" check before it | A test that leaves out each field in turn, before the pull request was opened | The same test |

## What I would do differently

I would write the design for risky tasks before any code, from the start. I would also decide earlier which review findings really block a merge. A reviewer that treats everything as urgent slows the work down and makes the important findings harder to see.

The same lesson came from my hardware projects. On an electronic keyboard, the agent put the keys in reverse order. On a robot, it swapped the left and right sensors. Both looked fine in the code. Now I write acceptance criteria and tests first, and I still test by hand.
