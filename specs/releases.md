# Release plan

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

## 13. Iteration plan

Each iteration is about one week of part-time work and ends with something that runs on the live URL. An iteration is done when: its features work on the deployed site; its tests pass in CI; the README is updated; and any agent mistake found is in the agent log. If an iteration runs long, cut features from it rather than move its exit check.

### Demo release

**I0 Walking skeleton**
- Repository, `CLAUDE.md`, `docs/agent-log.md`, this spec.
- .NET solution with the four layers; architecture tests (layer rules, no `IgnoreQueryFilters` outside the platform method).
- Vue 3 app: Naive UI, layout with sidebar, router, light and dark theme, mock mode switch, a "hello" page calling `/api/health`.
- Docker Compose: PostgreSQL, API, Nginx.
- CI on pull requests (lint, type check, unit and architecture tests); deployment of both containers to Azure Container Apps with Neon.
- Exit: the empty app is live at a public URL and CI is green.

**I1 Sign-in, roles and tenant isolation**
- FR-A1 to FR-A4: login, access token in memory, refresh token cookie, logout.
- Three seeded roles with fixed permissions and menus; `v-permission` and route guard; back-end policies.
- Two shared test organisations with an Org Admin and an Org User each; FleetAdmin, the Super Admin, created from secrets (FR-A4).
- Organisations, subscriptions and payments (FR-T1 to FR-T5); users with the user limit (FR-U1 to FR-U3, without vehicle assignment); each built on mock screens first (6.3).
- Tenant isolation rules 1, 2, 3 and 7 from section 7.1, with the first acceptance tests (read and update another organisation's record).
- Security log (FR-L2) and audit log interceptor (FR-L1), no screens yet.
- Exit: each role signs in and sees its own menu; isolation tests pass in CI.

**I2 Vehicles and records**
- Vehicle list (server-side paging and filters) and detail page; create and edit by Org Admin (FR-V1).
- Three status dimensions (FR-V9); operational status set by Org Admin.
- Assign vehicles to drivers, who can be linked to a user (FR-V4, FR-U3); an Org User reads every vehicle and adds records only for assigned vehicles (3.3).
- Compliance records (FR-V2) and manual odometer readings with the meter model (FR-V3, FR-V3a: lower readings rejected).
- Drivers, basic (FR-V4, without licences).
- Isolation tests for links between records (rule 3).
- Exit: an Org Admin adds a vehicle and a WoF record; the Org User can add a record to an assigned vehicle only.

**I3 Compliance engine**
- Rule model: rule packs, versions with effective dates, `replaces`, cumulative and exclusive relationships (FR-C1 to FR-C4a).
- Due items with more than one limit (FR-C3a); statuses with plain-language reasons; `missing_data` naming the missing fact.
- NZ rules: WoF (new vehicle, 4 to 14 years in both phases, over 14, pre-2000), CoF A rental, Rego, RUC, driver licence. Unit tests from the NZTA text, including the transition (FR-C4a).
- NSW: registration and safety check (section 9.1), to show a state-level pack.
- Date handling (NFR-9a); recalculation on change and daily job with tenant context (rule 4).
- Exit: the vehicle page shows each due item with its reason, and a WoF issued in October 2026 keeps its printed expiry.

**I4 To-dos, conflict review and dashboards**
- To-dos from due items, auto-close when a record meets the obligation (FR-R1 to FR-R3); unread count in the header.
- Conflict review (FR-C6): Needs review in red, provisional limits, resolution by Org Admin with reason, audit entry, return to service blocked (FR-V9), re-opening on fact change.
- Org Admin dashboard: needs review first, counts by compliance status, next 30 days of due items, to-dos and recently done.
- Org User dashboard: my vehicles, my to-dos, upcoming items.
- Exit: story steps 1 to 3 of section 2.2 work on the live site.

**I5 Telematics and live map**
- Webhook with HMAC, timestamp window and event IDs (FR-G2, FR-G2a); raw message inbox; one adapter.
- Delivery cases from FR-G2b: duplicates, late events, source priority, position jumps.
- Live state and sampled history (FR-G10); readings update distance and RUC due items (FR-G4).
- Simulator through the real webhook, one Auckland route set, seeded and reproducible (FR-G7).
- SignalR with server-assigned groups (FR-G9); integration log (FR-L3).
- Live map on the Org Admin dashboard: markers by state, click panel (FR-D1 to FR-D3, FR-D5).
- Remaining isolation tests: webhook with another organisation's device, SignalR group.
- Exit: story step 4 works on the live site; duplicate and replay tests pass.

**I6 Demo release**
- Playwright tests for the whole demo story; phone viewport check.
- Seed data that sets up the story (one due soon, one overdue, one conflict).
- README: what it is, architecture diagram, how to run it, screenshots, live link, test overview, the best agent-log entry.
- A short video of the story.
- Exit: the demo story runs end to end in under five minutes; this is the version linked in applications.

### Release 2

- **I7** Maintenance records and service schedules (FR-M1, FR-M2); costs (FR-M3); usage history from trips and by hand (FR-M4).
- **I8** CSV import with preview (FR-V6); full NSW pack with heavy vehicles; driver licence class check (FR-V8); plant and engine-hours obligations (FR-V0).
- **I9** Announcements (FR-N1 to FR-N9); log screens and CSV export (FR-L5); cost charts on the dashboard (FR-M5).

### Release 3

- **I10** Super Admin dashboard (subscriptions, payments and the user limit moved to I1).
- **I11** Database-driven menus and role editor; data dictionary and system parameter screens (FR-S1, FR-S2); default class sync (FR-J5).
- **I12** PWA (NFR-10); vue-i18n (NFR-9); map extras (clustering, filters, trails, follow, reverse geocoding: FR-D4); large-fleet seed and performance target (NFR-8); reports placeholder (FR-P1, FR-P2).
