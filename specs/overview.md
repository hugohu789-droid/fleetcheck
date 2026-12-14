# Overview: business problem, scope, demo story, decisions

Part of the product spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

## 1. Business problem

- Customers (construction, trades, logistics, rental fleets, enterprises) run fleets of vehicles, plant and drivers, from a handful to large fleets.
- They need to know what is due before a missed date turns into a fine or a vehicle off the road.
- Compliance is more than Rego, WoF and CoF. Every country, and often every state, has its own vehicle classes and rules, and they overlap.
- Where a vehicle is registered, what class it is and a few other facts decide which rules apply. The platform works this out for every vehicle.
- The platform is sold to organisations on a subscription and run by a platform operator.

## 2. Scope and phases

| Stage | Content | Purpose |
|---|---|---|
| Demo release (iterations I0 to I6) | See 2.1 | A deployed, complete story for the BONNET application |
| Release 2 (I7 to I9) | Maintenance, costs and usage; CSV import; announcements; log screens; full NSW rule pack; driver licence check | Broader fleet features |
| Release 3 (I10 to I12) | Super Admin dashboard; database-driven menus and role editor; data dictionary UI; default class sync; PWA; i18n; map extras; large-fleet performance | Platform and polish |
| Later | Adapters for real GPS providers, reminder emails, more jurisdictions, odometer replacement events, map for Org Users, geofences, report generation | Extensions |

### 2.1 Demo release scope

The demo release is judged on one story working end to end, not on the number of pages.

| Must be in the demo release | Later |
|---|---|
| Two shared test organisations, each with an Org Admin and an Org User (FR-A4); the Super Admin, FleetAdmin, created from secrets | A payment gateway (payments are entered by hand, FR-T3) |
| Organisations, subscriptions, payments and the user limit (FR-T1 to FR-T5, FR-U3) | |
| Vehicle list and detail, three status dimensions (FR-V9) | Full drivers, maintenance, costs and usage modules |
| A small set of verified NZ rules, plus NSW registration and safety check to show a state-level pack | Full NSW pack, more jurisdictions |
| Due, overdue, missing data and unknown, each with a plain-language reason | Announcements, data dictionary screens |
| Adding a compliance record updates the due item and closes the to-do | Database-driven menus, default class sync |
| Rule conflict review (FR-C6) | |
| Simulator to webhook to database to live map, with replay and duplicate protection | Several cities, trails, clustering, reverse geocoding |
| Tenant isolation tests (section 7.1), CI, deployment, agent log | PWA, charts beyond the basic cards, reports placeholder |

Rule versioning and the jurisdiction tree are built in the demo release, because they shape the data model, but only a few rules are filled in.

### 2.2 The demo story (about five minutes)

1. Sign in as the Org Admin of organisation A. One vehicle is due soon and one is overdue; each shows why (rule, dates, source).
2. Add a new WoF record to the overdue vehicle. The due item turns OK and its to-do closes.
3. One vehicle shows Needs review in red. Open it, see the two competing rules, choose one with a reason, and see it in the audit log.
4. Start the simulator. Vehicles move on the map in real time and the odometer and RUC due item update.
5. Show the test run where organisation A uses organisation B's vehicle IDs to read, change and link records, and every attempt fails.
6. Open `docs/agent-log.md` and walk through one real agent mistake: the commit, the failing test that caught it, and the rule or test added so it cannot come back.

## 14. Decisions made

1. Product name: OdoKoru (Hugo, 2026-12-14); trade mark and domain not checked yet; it is set in one place (`docs/phase-1/rename-map.md`).
2. The roadmap includes New Zealand and one Australian state (New South Wales); the demo release has NSW registration and safety check only.
3. Front end: static Vue build served by Nginx in Azure Container Apps, which also proxies `/api` to an internal-only back end.
4. Org Admins edit vehicle facts; Org Users only add records to their assigned vehicles.
5. Announcements: managed by the Super Admin; latest three on every dashboard, full text in a dialog.
6. Org Admins add their own users and assign vehicles to drivers (a driver can be linked to a user; Hugo, 2026-12-12); Org Users maintain odometer, maintenance, costs and usage for assigned vehicles.
7. Vehicle data can be updated by hand or from telematics; every value keeps its source, and a simulator provides demo data.
8. Audit, security, integration and application logs are recorded from the demo release; log screens come in Release 2.
9. The Org Admin dashboard has a live map of all vehicles; clicking a vehicle shows its live information.
10. A vehicle simulator generates live data and sends it through the real ingestion path; updates reach the dashboard in real time with SignalR.
11. Overlapping rules are declared as `replaces`, cumulative or exclusive. Only true conflicts (exclusive rules both matching, or more than one class matching) go to a person: the vehicle shows Needs review in red, uses the strictest limit of each kind provisionally, and cannot be returned to service until an Org Admin chooses the rule or class with a reason.
12. Vehicle status is split into operational, compliance and review status.
13. The first goal is the demo release in section 2.1; the rest follows the iteration plan.
14. Calendar dates are stored as dates; events as UTC timestamps; "today" uses the organisation's time zone.
15. Printed certificate expiry dates are never changed by a rule change.
16. Odometer readings, distance used and meter changes are kept apart; meter replacement is not supported in the demo release.
17. The test organisations' accounts are shared, with public passwords and limits on what can be done with them; the Super Admin, FleetAdmin, is created from secrets (FR-A4).
18. Payments are entered by the Super Admin; there is no payment gateway (FR-T3).

## 15. Coverage of the BONNET job ad

| What the ad describes | Where it is covered |
|---|---|
| Fleet management platform with built-in telematics | 4.5 Vehicles, 4.10 Telematics, live map in 4.7 |
| Manage vehicles, plant and drivers | 4.5 (asset types vehicle, trailer, plant; drivers; licence check) |
| Tell customers what is due before a missed date becomes a fine or a vehicle off the road | 4.6 Compliance engine, 4.8 To-dos and reminders, road-legal status (FR-V7) |
| Compliance is more than Rego, WoF and CoF | Obligation types: registration, WoF, CoF, RUC, NSW eSafety check, services, equipment certificates, driver licences |
| Every country and often every state has its own classes and rules, and they overlap | 4.4 Jurisdiction tree and vehicle classes, 4.6 rule packs per jurisdiction; overlaps declared as replaces, cumulative or exclusive, and true conflicts reviewed by an Org Admin (FR-C6); section 9 NZ and NSW |
| Where a vehicle is registered, its class and a few other facts decide which rules apply | Rules evaluate jurisdiction, class, use, GVM, fuel, registration dates (4.6) |
| Customers from a handful of vehicles to large, complex fleets | Multi-tenant model, CSV import (FR-V6), large fleet targets (large fleet targets in section 5) |
| Construction, trades, logistics, rental fleets, enterprises | Plant and hours-based obligations, rental CoF A, heavy vehicle CoF, organisation-level settings |
| A platform that is the base for a bigger roadmap | Rule packs, provider adapters, data dictionary, JSON attributes, Releases 2 and 3 and later work (section 2) |
| Going global | Jurisdiction tree, i18n-ready UI, locale formats, time zones and currency (section 5) |
| Stack: .NET, C#, Vue, PostgreSQL, Azure | Sections 6, 7, 8, 11 |
| Work across API, database, UI and infra | Full stack plus Docker, Nginx, CI/CD and Azure deployment |
| Bonus: multi-tenant B2B SaaS | Tenants, subscriptions, tenant isolation tests (sections 3, 4.2, 7) |
| Bonus: telematics, GPS, vehicle data, IoT | 4.10 ingestion, adapters, simulator, live map |
| Bonus: time-series data | Odometer, engine hours and position history (8.1, FR-G10) |
| Bonus: mobile development | Partly: responsive layout and PWA (section 5) show a usable phone experience; this is not native mobile development |
| Specs, conventions, architecture tests and automated checks written for agents as well as people | SPEC.md, CLAUDE.md, architecture and tenant tests, CI (sections 10, 12) |
| When a mistake gets through, fix the code and change the system so it cannot happen again | Agent log and rule updates (section 12) |
| Move fast, break nothing | Small slices, tests first, CI gates on every pull request |
| An 80% solution in 20% of the time | The demo release (2.1) cuts the scope to one complete story; the rest is planned but not built first (section 13) |

When this project is used in an application, it is described as an independent portfolio project that shows these skills, not as experience delivering a commercial fleet system.
