# Dashboards

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.7 Dashboards
Each role has its own dashboard with cards, charts and lists.

| Role | Content |
|---|---|
| Super Admin | Organisations by status; active subscriptions; subscriptions expiring in 30 and 90 days; subscription revenue by month; vehicles across the platform; recent sign-ins; platform to-dos |
| Org Admin | Vehicles needing review (red, at the top); vehicles by status (ok, due soon, overdue); costs this month by category; vehicles not reporting telematics; due items by obligation type; vehicles by class; next 30 days calendar of due items; to-dos and recently done; subscription status and limits used |
| Org User, and a role of vehicle scope `assigned` such as Driver | The same for the vehicles their roles reach (3.6): the whole organisation for an Organisation User, the vehicles assigned to their driver for a Driver |

**Live fleet map (Org Admin dashboard)**
- FR-D1 A map shows every vehicle in the organisation at its latest position, updated in real time without refreshing the page.
- FR-D2 Marker colour shows the vehicle's state: moving, idle (ignition on, not moving), parked (ignition off), offline (no data for more than 10 minutes, configurable). A compliance warning badge is added if the vehicle has overdue items.
- FR-D3 Clicking a marker opens a panel with live information: plate, make and model, assigned drivers (FR-V4), speed, heading, ignition, odometer, engine hours, fuel or battery level, last update time and source, address (reverse geocoded, cached), and compliance status. Links go to the vehicle page and its usage history.
- FR-D4 Map tools: marker clustering when zoomed out, filter by state and vehicle class, a vehicle list beside the map (a bottom sheet on phones) that highlights the vehicle on the map, "follow this vehicle", and the trail of the last 30 minutes.
- FR-D5 Summary counts above the map (moving, idle, parked, offline) update live.
- FR-D6 The map follows the light and dark theme.

All three dashboards show an **Announcements** card at the top (see 4.12).

#### Organisation dashboard (Org Admin and Org User; `dashboard:read`; 4.7)

| Method and path | Response |
|---|---|
| `GET /api/dashboard` | The organisation dashboard (Org Admin), or the same for the vehicles the caller may see (3.6) |

- **Response:** `needsReviewCount`; `complianceCounts` (`ok`, `dueSoon`, `overdue`, `unknown`); `notRoadLegalCount`; `dueByObligation` (`[{ obligationCode, obligationName, dueSoon, overdue }]`); `vehiclesByClass` (`[{ className, count }]`); `next30Days` (`[{ date, vehicleId, plate, obligationName, status }]`, by date, from the organisation's today, `IBusinessDate`); `subscription` (`planName`, `endDate`, `activeUserCount`, `userLimit`, `vehicleCount`, `vehicleLimit`).
- Archived vehicles are left out of every count and list.
- **Who gets what** (Hugo, 2026-12-09): an Org Admin gets the whole organisation. Every other role gets the same response, covering the vehicles its vehicle scope reaches (3.6; Hugo, 2026-12-13): the whole organisation for an Organisation User, only the vehicles assigned to their driver for a user whose roles are all `assigned`. `subscription` is filled only for a caller with `subscription:read` (the Org Admin) and is null otherwise, so an Org User never sees the subscription (3.3). A platform user belongs to no organisation and gets 403. Tests: a Driver user's token gets only its assigned vehicles' counts and `subscription` null; a platform user's token gets 403.
- The dashboard's to-do lists ("to-dos and recently done", 4.7) come from `GET /api/todos` (below).
- Not in this response, being later features: costs this month (Release 2), vehicles not reporting telematics and the live map (I5), announcements (Release 2). The Super Admin's platform dashboard gets its contract with its own task.

## Demo v1

Proposed 2026-12-10, for Hugo's review. Task 4, with `specs/todos.md`. Where this part differs from the text above, this part wins for Demo v1.

**Scope.** The Org Admin's dashboard on real data. Left out of the response until their features exist: `needsReviewCount` (rule conflicts), `vehiclesByClass` (vehicle classes) and `subscription` (frozen platform work). The Super Admin's platform dashboard and the live map come after Demo v1.

| Method and path | Permission | Response |
|---|---|---|
| `GET /api/dashboard` | `dashboard:read` | `complianceCounts` (`ok`, `dueSoon`, `overdue`, `unknown`), `notRoadLegalCount`, `dueByObligation` (`[{ obligationCode, obligationName, dueSoon, overdue }]`), `next30Days` (`[{ date, vehicleId, plate, obligationName, status }]`: overdue items first, then items due from today to today plus 30, by date) |

- Archived vehicles are left out of every count and list. A platform user gets 403.
- Every role gets the same shape, covering the vehicles its vehicle scope reaches (3.6).
- **Screen:** the dashboard (the existing home page for organisation users): cards for overdue, due soon, not road legal, unknown and OK, each a link to the Vehicles list with that filter; a table of due items by obligation; the next 30 days list, each plate a link to the vehicle; the first five open to-dos from `GET /api/todos`, with a link to the To-dos page. Works at 360 px.

**Acceptance criteria**
1. The counts match the vehicles' stored statuses; archived vehicles are not counted.
2. `next30Days` holds overdue items first, then items up to today plus 30 by date, and nothing later.
3. Kauri Freight's dashboard counts none of Harbour Rentals' vehicles (cross-tenant test); a platform user gets 403.
4. Each card's link opens the Vehicles list with the matching filter.

**Decided while building task 4** (Hugo approved the plan, 2026-12-12)
- `dueByObligation` always has the four obligations, in the vehicle page's order (registration, WoF, CoF, RUC), with zeros where nothing is due.
- `next30Days` holds only items with a due date: an item limited by distance alone (RUC) has no day to be listed on (FR-C3a); it is in the counts and has a to-do. Overdue items come by date, earliest first; ties by plate.
- Which vehicles the figures cover follows the user's vehicle scope since task 5 (3.6). Until the editable roles (2026-12-13) an Org User got zeros and empty lists.
- A platform user keeps the existing system status page at `/`: the platform dashboard comes after Demo v1.
