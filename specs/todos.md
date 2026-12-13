# To-dos and reminders

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.8 To-dos and reminders
- FR-R1 To-dos are created automatically from due items (`due_soon`, `overdue`) and from platform events (subscription expiring), and can also be created by hand.
- FR-R2 A to-do has: title, link to the vehicle or organisation, due date, priority, assignee, status (open, done, dismissed), completed by and at.
- FR-R3 Recording a compliance record that meets an obligation closes its to-do automatically.
- FR-R4 In-app notifications with an unread count in the header. Email reminders later.

#### To-dos (FR-R1 to FR-R3; `todo:read`, `todo:write`)

| Method and path | Request | Response |
|---|---|---|
| `GET /api/todos` | `page`, `pageSize`, `status` (`open`, `done`, `dismissed`; default `open`), `priority`, `assignedToMe` (`true`), `sort` (`dueDate`, `priority`, `completedAt`; default `dueDate`) | List of to-dos |
| `POST /api/todos` | `title` (1 to 200 characters), `dueDate`, `priority`, `vehicleId` (optional), `assigneeId` (optional) | 201: To-do |
| `POST /api/todos/{id}/done` | `rowVersion` | To-do |
| `POST /api/todos/{id}/dismiss` | `rowVersion` | To-do |

- **To-do:** `id`, `title`, `source` (`due_item`, `manual`), `priority` (`high`, `normal`, `low`), `status` (`open`, `done`, `dismissed`), `dueDate`, `vehicle` (`{ id, plate }` or null), `assignee` (`{ id, displayName }` or null), `completedBy` (`{ id, displayName }` or null), `completedAt` (null while open), `rowVersion`.
- `vehicleId` and `assigneeId` are loaded through the tenant filter; another organisation's gets 404 (7.1 rule 3). The assignee must be an active user of the organisation, or 400 on `assigneeId`.
- **Creating:** an Org Admin may link any vehicle of the organisation and assign any active user. An Org User may link only a vehicle assigned to them, or none (an unassigned vehicle of the organisation gets 403), and may assign only themselves, or no one (another user gets 400 on `assigneeId`), so every to-do an Org User creates is one they can see. Tests for both, next to the cross-tenant tests.
- A user sees the to-dos of the vehicles their roles reach (3.6); any other gets 404. With `vehicle:write` they close any of those; without it, only those of vehicles assigned to their driver (403 otherwise). To-dos assigned to a person come with assignees, after Demo v1.
- Closing a to-do with a stale `rowVersion`, or one that is no longer open, gets 409 `row-changed` (a to-do closed since it was read has a new `rowVersion`). A to-do from a due item closes itself when a record meets the obligation (FR-R3); closing it by hand is allowed too.
- The Super Admin's platform to-dos (FR-R1, subscriptions ending) come with the subscription task.

## Demo v1

Proposed 2026-12-10, for Hugo's review. Task 4, with `specs/dashboard.md`. Where this part differs from the text above, this part wins for Demo v1.

**Scope.** To-dos made and closed by the engine, and closed or dismissed by hand. After Demo v1: creating a to-do by hand (`POST /api/todos`), assignees, notifications (FR-R4) and platform to-dos.

**From due items** (FR-R1, FR-R3), in the same recalculation as the due items (`specs/compliance-engine.md`, Demo v1):
- A due item that is `due_soon` or `overdue` has one open to-do. Title: "WoF due 5 January 2027 for ABC123" (or "RUC due at 250,000 km for ABC123"). Due date: the item's `dueDate`, or today for an item with only a distance limit. Priority: `high` when the item makes the vehicle not road legal, otherwise `normal`.
- When the item changes (due soon to overdue, a new due date), the same open to-do is updated.
- When a record or reading makes the item `ok`, its open to-do is closed: status `done`, `completedBy` null (closed by the system), `completedAt` now (FR-R3).
- A dismissed to-do stays dismissed for that due date or reading; a new due date or reading for the same item makes a new to-do.

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `GET /api/todos` | `todo:read` | `page`, `pageSize`, `status` (default `open`), `priority`, `sort` (`dueDate`, `priority`, `completedAt`; default `dueDate`) | List of to-dos (7.2 above; `source` is `due_item`) |
| `POST /api/todos/{id}/done` | `todo:write` | `rowVersion` | To-do |
| `POST /api/todos/{id}/dismiss` | `todo:write` | `rowVersion` | To-do |

- A stale `rowVersion`, or a to-do no longer open, gets 409 `row-changed`. Who sees and closes which to-dos: 7.2 above and 3.6.
- **Screen:** the To-dos page (the existing menu entry): open, done and dismissed tabs, each to-do with its vehicle link, due date and priority, and Done and Dismiss buttons. Works at 360 px.

**Acceptance criteria**
1. A vehicle whose WoF falls due soon gets one open to-do; recalculating again makes no second one.
2. Adding a WoF record that meets the item closes its to-do (the demo story's step 2).
3. Done and dismiss work, a stale `rowVersion` gets 409, and a dismissed to-do is not reopened for the same due date.
4. With Kauri Freight's token, a Harbour Rentals to-do's ID with its real `rowVersion` gets 404 on done and dismiss and stays open (cross-tenant test).

**Decided while building task 4** (Hugo approved the plan, 2026-12-12)
- **A to-do belongs to its vehicle, obligation and limit:** the item's due date, or its RUC end reading. "A new due date or reading" means a new limit, not each new odometer reading. While open, a to-do follows its item (status, limit, plate in the title); at most one is open per vehicle and obligation.
- **Closed by a person stays closed for its limit:** marked done or dismissed by hand while the item is still due, no new to-do is made until the limit changes. One the system closed does not hold back a new one.
- **The item stops being due without being met** (now `missing_data`, the obligation no longer applies, or the vehicle is archived): its open to-do is dismissed by the system (`completedBy` null). An archived vehicle gets no to-dos; archiving recalculates at once.
- **Priority** is `high` for an overdue registration, WoF or CoF (the vehicle is not road legal), otherwise `normal`.
- **Due date of a distance-only item:** the day the to-do was opened, kept while it stays open.
- **Who sees what:** the to-dos of the vehicles the user's vehicle scope reaches (3.6). `vehicle` in a to-do also has `assignedToMe`, true when the vehicle is assigned to the driver linked to the signed-in user, so the page shows Done and Dismiss only where they work. A platform user gets 403.
- **Audit:** to-dos are audited like other business data. The engine's writes carry the actor of the request that caused them: the person whose record, reading or vehicle change triggered the recalculation, or none for the daily job.
