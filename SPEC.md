# FleetCheck: System Specification

Version 0.9 (December 2026). Draft for review before implementation with Claude Code.

FleetCheck is a multi-tenant fleet compliance platform. It works out which compliance rules apply to each vehicle, based on where it is registered, its class and a few other facts, and warns before anything falls due. It is an independent portfolio project modelled on the problem BONNET describes, built on .NET, Vue 3 and PostgreSQL to show how I work with AI coding agents. It is not a commercial fleet system and is not presented as one.

This document is the full roadmap. The first goal is a much smaller **demo release** (section 2.1): one complete, deployed story that can be shown in a few minutes, plus real evidence of how the AI agents were checked and corrected. Everything else is built after that, in the order of section 13.

---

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

## 3. Roles and permissions (RBAC)

### 3.1 Roles

| Role | Scope | Summary |
|---|---|---|
| Super Admin | Whole platform | Manages organisations, subscriptions, system defaults (jurisdictions, default vehicle classes, rule packs, data dictionary, system settings) and platform users |
| Organisation Admin | One organisation | Adds and manages the organisation's users and assigns vehicles to them; manages vehicles, drivers, telematics devices, its own vehicle classes (copied from defaults and adjusted) and reminder settings; sees all of the organisation's data and logs |
| Organisation User | One organisation | Works with the vehicles assigned to them: updates odometer readings, adds inspection, maintenance, cost and usage records, handles to-do items; cannot edit vehicle facts; read-only for everything else in the organisation |

### 3.2 Model

- Permissions are fine-grained codes, e.g. `vehicle:read`, `vehicle:write`, `tenant:manage`, `class:customise`, `report:generate`.
- Roles are sets of permissions. The three roles above are seeded as system roles; the model allows more roles later without code changes.
- Organisation users are stored in `app_user` (tenant-owned), with their roles in `user_role`. Super Admins and other platform users are stored in `platform_user`, with their roles in `platform_user_role`. Each role has a scope, platform or organisation, and can only be given to a user of the same kind, so nobody in an organisation can be made Super Admin (FR-U2). Email is unique across both tables, because login is by email alone (FR-A1).
- Menus are stored in the database and linked to a permission. After login, the back end returns the user's permissions and the menu tree they are allowed to see.
- The front end builds the sidebar and adds routes from that menu tree. A `v-permission` directive hides buttons the user cannot use.
- **The back end is the real gate.** Every API endpoint checks the permission with a policy (`[Authorize(Policy = "vehicle:write")]`). Hiding a menu is only for usability.
- Organisation users can only reach data in their own organisation (tenant isolation, see section 7.1).
- In the demo release, the three roles, their permissions and the menu per role are seeded and fixed. The role editor and database-driven menus come in Release 3; the permission checks on the back end are the same in both.

### 3.3 Menu per role (Releases 1 to 3)

| Menu | Super Admin | Org Admin | Org User |
|---|---|---|---|
| Dashboard | Platform dashboard | Organisation dashboard | My dashboard |
| To-do | Platform to-dos (e.g. subscriptions ending) | All organisation to-dos | My to-dos |
| Organisations and subscriptions | Yes | No | No |
| Vehicles | No | All, edit vehicle facts and records | Assigned: add records only; others: read |
| Drivers | No | Read/write | Read |
| Maintenance, costs, usage | No | All vehicles, read/write | Assigned vehicles: add and edit own entries |
| Telematics devices | Providers and integration settings | Organisation devices, link to vehicles | No |
| System logs | All logs | Own organisation's logs | No |
| Vehicle classes | System defaults | Organisation classes (customise) | Read |
| Compliance rules | Rule packs (read/write) | Read | Read |
| Announcements | Manage (create, publish, archive) | Read | Read |
| Reports | Yes (Coming soon) | Yes (Coming soon) | Yes (Coming soon) |
| Users and roles | Platform users; shared accounts of any organisation (FR-A4) | Organisation users | No |
| Subscription | No (under Organisations) | Read own subscription and payments (7.2) | No |
| System settings | Data dictionary, system parameters | Organisation settings | No |
| Profile | Yes | Yes | Yes |

## 4. Functional requirements

### 4.1 Authentication
- FR-A1 Login with email and password; passwords hashed with ASP.NET Core Identity's hasher. The password is at most 256 characters; a longer one gets 400 with the field named, as does one containing NUL (section 7).
  - **Rate limit:** at most 10 sign-in attempts a minute per client IP and email, and 30 a minute per client IP, in fixed one-minute windows; every attempt counts, successful or not. Over the limit, the API returns 429 with problem details and a `Retry-After` header. There is no limit per email alone, because then anyone could lock out a known account, and the shared accounts' emails are public (FR-A4). The client IP is the real one from the forwarded headers, so the limit needs the forwarded-headers task first.
  - **Organisation not active:** users of a suspended or cancelled organisation (FR-T1), or of one whose subscription has ended (FR-T4), cannot sign in. The password is checked first, as for every sign-in: a wrong password or an unknown email gets the usual "email or password is incorrect" answer whatever the organisation's status, so the status is never revealed to someone without the password. Only with the right password is the sign-in refused, with 403 and problem details saying either that the organisation has been suspended (suspended or cancelled) or that its subscription has ended; no tokens are issued. The sign-in page shows that message. A trial organisation signs in as an active one. The Super Admin belongs to no organisation and is not affected.
  - **Must change password:** an account marked "must change password" (set when a user is created or its password reset, and for an organisation's first Org Admin, FR-U1, FR-T5) signs in as usual, but every endpoint except `GET /api/auth/me`, change password, refresh and logout refuses it with 403 and problem details until it changes its password. The mark is read from the database on every request, not from the access token, so it applies at once when set and stops at once when cleared. The front end sends the account to the change-password page. Changing the password clears the mark.
- FR-A2 Short-lived JWT access token (15 minutes) plus a refresh token (7 days). See section 6.3 for storage.
  - **Absolute session lifetime:** a sign-in starts a token family, and the family ends 30 days after that first sign-in, however often it is refreshed. A refresh after that returns 401, and the user signs in again.
  - **Organisation not active:** a refresh by a user of a suspended or cancelled organisation (FR-T1), or of one whose subscription has ended (FR-T4), is refused with 401, and that attempt revokes all the user's refresh tokens, as for a disabled account.
  - **Cleanup:** a daily job deletes refresh token rows 30 days after they expire or are revoked. It runs for each organisation inside that organisation's tenant scope (section 7.1 rule 4). Super Admin tokens (`platform_refresh_token`) belong to no organisation and are deleted in a separate step with no tenant scope.
- FR-A3 Logout revokes the refresh token. Change password from the profile page.
  - **Change password** (`POST /api/auth/change-password`) is for every signed-in account, organisation users and the Super Admin alike. Checks, in this order: first the request alone, with no account data: the current password is given and at most 256 characters (the sign-in cap, FR-A1), and the new password is 8 to 256 characters, with no rules on kinds of characters (apart from NUL, which no string may contain; section 7), and differs from the current password as sent, or 400 with the fields named; then a shared account is refused with 403 problem details (FR-A4); then the current password must be right, or 400 with the field named. The current password is checked last, so a right guess cannot be confirmed without changing the password and signing out every other session.
  - **Rate limit:** at most 5 attempts a minute per account, in fixed one-minute windows. It is checked before the checks above, and every attempt counts, successful or not, a shared account's included. Over the limit, 429 with problem details and a `Retry-After` header. A stolen access token (15 minutes, FR-A2) so gives at most about 80 guesses at the current password, not thousands. This limit is separate from the sign-in limit (FR-A1).
  - On success, "must change password" is cleared and "password changed at" set (FR-U1), and every other refresh-token family of the account is revoked in the same transaction. The session that made the change is the family of the refresh cookie sent with the request; it stays signed in only if that cookie is a live refresh token of the same account (not revoked, not expired, and its family within the 30-day session lifetime, FR-A2), and otherwise every family is revoked. The other sessions' access tokens keep working until they expire (up to 15 minutes, FR-A2); this is accepted.
- FR-A4 Shared accounts and the platform administrator.
  - **Shared accounts.** Two seeded test organisations, each with an Org Admin and an Org User, with fixed passwords, listed on the sign-in page when shared accounts are switched on. Their passwords are public, so each is flagged as shared (`is_shared` on `app_user`, renamed from `is_demo` by expand then contract, `docs/database.md`). Later, the Super Admin may mark a new organisation user as shared when creating it (FR-U1).
  - **What may be done with a shared account:**
    - A shared account cannot change its own password (FR-A3).
    - A shared Org Admin may create, edit and disable the non-shared users of its own organisation, within the user limit (FR-U3), so visitors can try those features. It may not change, disable or reset the password of any shared account, its own included.
    - The emails a shared Org Admin sets, when creating or editing a user, must be on the reserved test domain the shared accounts use (`@demo.fleetcheck.test`); any other email gets 400 with the field named. Emails are unique across every organisation and both user tables (3.2), so without this anyone with the public password could find out which emails exist elsewhere, FleetAdmin's included, or take real people's emails.
    - Only the Super Admin may change a shared account: disable it, change its roles, rename it or reset its password, through the platform endpoints of section 7.1 (rule 1, exception) with the platform permission `org_user:manage`. A reset of a shared account does not set "must change password", because the account could never change it.
    - Nobody may change a shared account's email.
    - These rules are enforced in Domain, where every such change passes, with a test for each action. Business data (vehicles, records and the like) stays editable. There is no automatic reset; whether to remove the test organisations is decided at the README and exit check task (I1).
  - **FleetAdmin, the Super Admin.** No platform user is seeded with a password, and no fixed password for a platform user appears in the repository; the one exception is the mock-only Super Admin of 6.3, which never reaches the API or the live build. At start-up the API creates FleetAdmin from two secrets, its email and initial password (GitHub and Container Apps secrets, section 11), when no platform user has that email. If an organisation user already has that email, start-up creates nothing and logs an error, because email is unique across both user tables (3.2).
    - **The secrets.** A secret counts as set when it is not empty and not only white space.
      - Neither set (tests, local runs): nothing is created, and the API starts.
      - Only one set, or a bad value: the API does not start.
      - The email must be a valid email (3.2) that is not on the reserved shared-account domain `@demo.fleetcheck.test`, in any case. A shared Org Admin may set emails on that domain, so FleetAdmin's email could otherwise be taken through the UI.
      - The initial password follows FR-A3's rules for a new password.
      - The deploy checks the same before the migrations, and stops if either secret is missing or bad.
    - **Start-up never changes an existing platform user.** It never resets the password from the secret and never re-enables a disabled account, so once FleetAdmin exists the initial-password secret has no effect.
    - **Two API instances starting together:** the unique email index (3.2) lets one insert win; the other creates nothing.
    - **Changing the email secret** creates another Super Admin with the new email, with a warning in the log; the first stays until it is disabled. This is accepted: whoever can change the secret can already read the database, and it is the way back in if FleetAdmin's password is lost.
    - **No application log contains either secret.** The error for an email already used by an organisation user names no email, user or organisation. The audit log (FR-L1) records FleetAdmin's row, email included, as for every platform user.
    - **FleetAdmin does not get "must change password"** (FR-A1): only Hugo knows its initial password, and he changes it himself on the profile page (FR-A3).
  - **The old public Super Admin goes**, in this order on the live site: FleetAdmin exists first; then the API, at start-up, disables the old Super Admin and revokes its refresh tokens (no delete), so its public password stops working. It does so only once another active Super Admin exists, and tries again at each start until then. It is removed from the seed, from `GET /api/auth/demo-accounts`, from the sign-in page and from the README.
  - **A database error in either start-up step** (creating FleetAdmin, disabling the old Super Admin) is logged, with neither secret, and the API starts anyway; the next start tries again. Both steps are safe to repeat, and a database hiccup at start should not take the site down. A bad secret still stops the API (above).

### 4.2 Organisations and subscriptions (Super Admin)
- FR-T1 Create, edit, suspend, cancel and reactivate organisations.
  - **Attributes:** internal UUID and a readable code (`FC-0001`, unique, generated); trading name; legal name; NZBN (optional, 13 digits); GST number (optional); country and region; time zone; currency; status (trial, active, suspended, cancelled); internal notes (Super Admin only); primary contact name, email and phone; billing email; physical address; postal address.
  - **Status:** trial works like active. **Suspending** or **cancelling** an organisation revokes all its users' refresh tokens in the same transaction, and its users cannot sign in or refresh (FR-A1, FR-A2). Access tokens already issued are not revoked; they expire within 15 minutes (FR-A2), which is accepted. Moving it back to trial or active lets its users sign in again; tokens revoked before stay revoked. The Super Admin belongs to no organisation and is not affected.
- FR-T2 Each organisation has one subscription, managed by the Super Admin: plan name; start date and end date (optional: a subscription with no end date does not end); billing cycle (monthly or annual); user limit (default 10); vehicle limit; unit price excluding GST, per vehicle per month; GST rate; currency; auto-renew.
  - **History:** every change adds a row to the subscription history (effective from and to, the limits, the price, changed by, reason); rows are never overwritten or deleted.
  - **Who reads and writes:** the subscription, its history and its payments are tenant-owned (section 7.1). The Org Admin may only read their own organisation's, through the tenant filter. Every write needs the platform permission `tenant:manage` and is made by the Super Admin through the platform endpoints of section 7.1 (rule 1, exception), inside `TenantScope.For` that organisation; the Super Admin lists across organisations through `PlatformQuery`.
  - The two test organisations (FR-A4) each have a seeded subscription with no end date.
- FR-T3 Payments, entered by the Super Admin; there is no payment gateway. Each row: date received, amount, GST amount, currency, method, reference, invoice number, period covered, status (received, refunded), recorded by.
  - **Append-only:** a row is never changed or deleted; a correction is a new row. A refund is a new row with status refunded, a positive amount and a link to the payment it refunds. The refunds linked to a payment may not add up to more than that payment.
  - Money is `decimal` in C# and `numeric(12,2)` in PostgreSQL, never floating point (`docs/database.md`).
- FR-T4 The end date is the last day of access, in the organisation's time zone (NFR-9a). From the day after it, the organisation is treated as suspended, with its own sign-in message, "subscription ended" (FR-A1, FR-A2). A to-do is created for the Super Admin 30 days before the end date.
- FR-T5 Creating an organisation also creates its first Organisation Admin user, with a temporary password shown once and "must change password" set (FR-A1), and its first subscription with the defaults (user limit 10). Copying the default vehicle classes for its jurisdiction comes with the vehicle classes (I3).

### 4.3 Users (Super Admin, Org Admin)
- FR-U1 Create, edit and disable users; assign roles; reset password. Users are disabled, never deleted.
  - **Creating a user** and **resetting a password** each give a temporary password, shown once, and set "must change password" (FR-A1), except for a shared account (FR-A4), which could never clear the mark.
  - **A reset** and **disabling a user** each revoke all the account's refresh tokens in the same transaction, so no earlier session lives on.
  - **Organisation users:** email, display name, phone (optional), job title (optional), status, roles, shared (FR-A4), must change password, password changed at, last signed in at, disabled at, disabled by.
  - **Platform users:** email, display name, phone (optional), status, roles, must change password, password changed at, last signed in at.
- FR-U2 An Org Admin can only manage users in their own organisation and cannot grant Super Admin.
- FR-U3 Org Admins add Org Users to their own organisation and assign vehicles to them. The subscription's user limit (FR-T2) counts active users only. Creating a user locks the organisation's row, so two requests cannot both take the last place. A vehicle can have one or more assigned users; assignments have start and end dates, and the history is kept.

### 4.4 Jurisdictions and vehicle classes
- FR-J1 Jurisdictions form a tree: country, then state or region (e.g. `NZ`, `AU`, `AU-QLD`). Rules and classes can be set at either level. A state inherits its country's rules. A state rule replaces a country rule only when it says so explicitly (see FR-C6); being at a lower level is not enough.
- FR-J2 The Super Admin maintains **default vehicle classes** per jurisdiction: code, name, description, GVM range, number of axles, attributes that apply (e.g. seats, towing capacity) and default obligation settings.
- FR-J3 When an organisation is created, the defaults for its jurisdiction are **copied** into the organisation's own classes, keeping a link to the default they came from.
- FR-J4 An Org Admin can rename, adjust reminder thresholds, hide classes, or add their own classes. Changes affect only their organisation.
- FR-J5 When the Super Admin updates a default class, organisations that have not changed that class get the update; those that have are flagged "default changed" and can review the difference and accept or keep their version.

### 4.5 Vehicles and drivers
- FR-V0 **Asset types**: every asset is a `vehicle` (road vehicle), `trailer` or `plant` (non-road equipment such as excavators, forklifts, generators). Plant is tracked mainly by engine hours rather than kilometres; its obligations (servicing, equipment certificates) can be hours-based or date-based. The asset type decides which fields and rules apply.
- FR-V1 Create, edit, archive vehicles: plate, VIN, make, model, year, jurisdiction, organisation vehicle class, use (private, rental, commercial), GVM, fuel type, first registered in NZ, first registered anywhere, assigned user, assigned driver, photo (optional), extra attributes defined by the class (stored as JSON, see section 8.4).
- FR-V2 Record compliance records: obligation, date met, expiry date or end odometer, certificate number, notes, attachment (optional).
- FR-V3 Record odometer readings by hand, or receive them automatically from telematics (see 4.10). Each value records its source.
- FR-V3a **Odometer model.** Three things are kept apart:
  - the **meter reading** shown on the dashboard of the vehicle (`odometer_reading`);
  - the **distance used** for RUC, service intervals and cost per km, which only ever increases;
  - **meter change events** (meter replaced or corrected: last reading of the old meter, first reading of the new one, date, reason).
  In the demo release meter changes are not supported. A reading lower than the last one is rejected, logged, and creates a to-do saying the case needs manual handling. Meter change events come later (see section 2).
- FR-V4 Drivers: name, licence number, licence class, licence expiry (a licence expiry is also an obligation and produces due items).
- FR-V5 The vehicle list respects subscription limits (maximum vehicles).
- FR-V6 **Bulk import** of vehicles and drivers from CSV, so a large fleet can be set up quickly: download a template, upload, preview with row-level validation errors, then confirm. Imported values record their source as `import`.
- FR-V9 **Vehicle status has three separate dimensions**, because a vehicle can be in the workshop, have a rule conflict and an expired WoF at the same time, and one status value would lose information.

  | Dimension | Values | Set by |
  |---|---|---|
  | Operational status | `in_service`, `off_road`, `archived` | Org Admin |
  | Compliance status | `ok`, `due_soon`, `overdue`, `unknown` (missing data) | Calculated from due items: the worst one wins |
  | Review status | `clear`, `needs_review` | Calculated by the engine (FR-C6); cleared only by an Org Admin decision |

  - **The blocked action is returning a vehicle to service.** A vehicle cannot be moved to `in_service` (including when it is created) while its review status is `needs_review` or a critical obligation is overdue (FR-V7). The back end rejects the change with a validation error; the front end disables the option and says why.
  - If a conflict or an overdue item appears on a vehicle that is already in service, the system does not take it off the road by itself, because that is the customer's operational decision. It shows the vehicle in red and creates a high-priority to-do.
  - Lists and the map can filter on each dimension separately.
- FR-V7 **Not road legal** is derived, not stored: a vehicle is not road legal when a critical obligation (registration, WoF, CoF) is overdue. It shows in red on lists, the vehicle page and the map, and a high-priority to-do is created.
- FR-V8 **Driver and vehicle check**: each vehicle class has the licence classes allowed to drive it. Assigning a driver whose licence class does not cover the vehicle, or whose licence has expired, shows a warning and creates a to-do.

### 4.6 Compliance engine
- FR-C1 For each vehicle, pick the rule pack for its jurisdiction (state first, then country) and evaluate each rule that is in effect on the evaluation date.
- FR-C2 A rule returns: applies or not, next due date and/or due odometer, and a plain-language reason with the rule's source.
- FR-C3 Status: `overdue`, `due_soon` (within the organisation's threshold, default 30 days or 1,000 km), `ok`, `not_applicable`, `missing_data` (e.g. no first registration date). `missing_data` names the fact that is missing, so the user knows what to enter.
- FR-C3a **A due item can have more than one limit**: a date, a distance and engine hours (for example "12 months or 10,000 km"). Each limit is kept and shown separately; the item becomes due when **any** of them is reached. Dates, kilometres and hours are never compared with each other.
- FR-C4 Rules are versioned with effective-from and effective-to dates, so a rule change applies from the right date.
- FR-C4a **Rule changes do not rewrite existing certificates.** When a compliance record holds the expiry date printed on the certificate or label, that date is the due date until a new record replaces it. A new rule interval applies from the next inspection on or after the rule's effective date. The engine calculates a due date from rules only when no record gives one.
- FR-C5 Due items are recalculated when vehicle data or records change, and by a daily job. Recalculation may change calculated due dates; it never changes dates stored on compliance records (FR-C4a). A test checks that a WoF issued in October 2026 keeps its printed expiry after the 1 November 2026 rule change.
- FR-C6 **Overlapping rules.** When more than one rule applies to the same obligation, the relationship between them is declared in the rule pack, not guessed from the jurisdiction level:

  | Relationship | Meaning | Engine behaviour |
  |---|---|---|
  | `replaces` | One rule explicitly replaces another (e.g. a state rule that replaces the country rule, or a rental rule that replaces the general WoF rule) | Only the replacing rule is used; the reason shows which rule it replaced |
  | Cumulative (the default) | Both requirements must be met | Both produce due items |
  | Exclusive group | Only one rule in the group should ever apply | If more than one matches, the facts or the rule pack are wrong: this is a **conflict** |

  A conflict is also raised when the vehicle's facts match more than one vehicle class. Only conflicts go to a person; the other cases are handled automatically, so customers are not asked to interpret regulations.

  When there is a conflict:
  - The engine does not pick a rule silently. The vehicle's review status becomes **Needs review**, and the matching rules are shown side by side with their reasons and due dates.
  - It is shown **in red** everywhere the vehicle appears: vehicle list, vehicle page, dashboard and map marker, with a banner on the vehicle page explaining the conflict.
  - A high-priority to-do is created for the Org Admins of the organisation.
  - Until it is resolved, the due item is **provisional** and uses the strictest result **for each kind of limit separately**: the earliest date, the lowest distance and the lowest engine hours from the matching rules (FR-C3a). It becomes due when any of these is reached.
  - **Only an Org Admin can resolve it**, by choosing the vehicle class or the rule that applies and entering a reason. The decision, who made it and when are saved and written to the audit log.
  - **The vehicle cannot be returned to service while it is under review** (FR-V9).
  - The decision is re-checked when the vehicle's facts, its class or the rule pack change. If the conflict is no longer the same, the vehicle returns to Needs review.
  - Tests cover: replaces, cumulative and exclusive cases; conflict detected; red status; return to service blocked; provisional limits per kind; resolution by Org Admin only; Org User cannot resolve; re-opening after a fact change.
- FR-C7 Units and formats follow the jurisdiction (km in NZ and Australia; miles possible for future jurisdictions).
- FR-C8 The Super Admin can view rule packs and their versions. Rule logic lives in code (with parameters in the database), not in user-written scripts.

### 4.7 Dashboards
Each role has its own dashboard with cards, charts and lists.

| Role | Content |
|---|---|
| Super Admin | Organisations by status; active subscriptions; subscriptions expiring in 30 and 90 days; subscription revenue by month; vehicles across the platform; recent sign-ins; platform to-dos |
| Org Admin | Vehicles needing review (red, at the top); vehicles by status (ok, due soon, overdue); costs this month by category; vehicles not reporting telematics; due items by obligation type; vehicles by class; next 30 days calendar of due items; to-dos and recently done; subscription status and limits used |
| Org User | My assigned vehicles and their status; my to-dos and recently done; upcoming items for my vehicles |

**Live fleet map (Org Admin dashboard)**
- FR-D1 A map shows every vehicle in the organisation at its latest position, updated in real time without refreshing the page.
- FR-D2 Marker colour shows the vehicle's state: moving, idle (ignition on, not moving), parked (ignition off), offline (no data for more than 10 minutes, configurable). A compliance warning badge is added if the vehicle has overdue items.
- FR-D3 Clicking a marker opens a panel with live information: plate, make and model, assigned user or driver, speed, heading, ignition, odometer, engine hours, fuel or battery level, last update time and source, address (reverse geocoded, cached), and compliance status. Links go to the vehicle page and its usage history.
- FR-D4 Map tools: marker clustering when zoomed out, filter by state and vehicle class, a vehicle list beside the map (a bottom sheet on phones) that highlights the vehicle on the map, "follow this vehicle", and the trail of the last 30 minutes.
- FR-D5 Summary counts above the map (moving, idle, parked, offline) update live.
- FR-D6 The map follows the light and dark theme.

All three dashboards show an **Announcements** card at the top (see 4.12).

### 4.8 To-dos and reminders
- FR-R1 To-dos are created automatically from due items (`due_soon`, `overdue`) and from platform events (subscription expiring), and can also be created by hand.
- FR-R2 A to-do has: title, link to the vehicle or organisation, due date, priority, assignee, status (open, done, dismissed), completed by and at.
- FR-R3 Recording a compliance record that meets an obligation closes its to-do automatically.
- FR-R4 In-app notifications with an unread count in the header. Email reminders later.

### 4.9 Maintenance, costs and usage history
Org Admins can manage these for all vehicles; Org Users for their assigned vehicles (they can edit and delete only their own entries, within 7 days).

- FR-M1 **Maintenance records**: date, odometer, type (from the data dictionary: scheduled service, repair, tyres, battery, inspection), description, workshop, parts, labour, cost, next service due by date and/or km, attachments (invoice, photos).
- FR-M2 **Service schedules**: each vehicle can have a service interval (e.g. every 10,000 km or 12 months, whichever comes first). The next service is a due item like any compliance obligation, so it appears in to-dos and dashboards.
- FR-M3 **Costs**: date, category (fuel, charging, road user charges, tolls, parking, insurance, registration, repairs, other), amount, GST, supplier, payment method, receipt attachment, optional fuel litres or kWh and odometer. Maintenance costs are linked to their maintenance record, not entered twice.
- FR-M4 **Usage history**: who used the vehicle and when: user or driver, start and end time, start and end odometer, purpose (business, private, travel to work), notes. Entered by hand or created from telematics trips.
- FR-M5 Cost reports on the dashboard: cost per vehicle, per category and per month; cost per km where odometer data allows.

### 4.10 Telematics (GPS) integration and data sources
Vehicle data can be updated by hand or automatically from GPS and telematics devices.

- FR-G1 **Devices**: Org Admins register devices (provider, device ID, SIM or serial, status) and link each device to one vehicle at a time, with link history.
- FR-G2 **Ingestion**: a provider-neutral endpoint receives readings by webhook (`POST /api/telematics/{provider}/events`, authenticated with a per-organisation API key and HMAC signature). Polling providers are supported by a background job. Each provider has an adapter that maps its format to the internal model, so adding a provider does not change the core. The organisation is taken from the API key, never from the message body, and the device must belong to that organisation.
- FR-G2a **Replay protection.** The HMAC proves who sent a message, not that it is new. The signature also covers a timestamp header; requests more than 5 minutes old (configurable) are rejected. Every event has an ID (from the provider, or a hash of device, time and content when the provider sends none), and an ID already seen is ignored.
- FR-G2b **Delivery problems** and the expected behaviour:

  | Case | Expected behaviour |
  |---|---|
  | The same event is sent twice | Stored once; no second usage record or extra distance (unique key on provider, device and event ID) |
  | An older event arrives late | Kept in the history, but does not overwrite a newer live state (compare event time with the live state's time) |
  | Same time, different sources (e.g. manual and telematics odometer) | Both kept; the source priority set per organisation decides the current value (default: telematics). If they differ by more than a threshold, a to-do asks for review |
  | A signed request is replayed | Rejected by the timestamp window and the event ID check (FR-G2a) |
  | Position jumps (implied speed above 250 km/h, configurable) | The point is stored and marked as an anomaly; it is not used for distance or trips, and the map does not jump to it |
  | Odometer goes down | Rejected and logged (FR-V3a) |
- FR-G3 **Data received**: position (latitude, longitude, speed, heading), odometer, engine hours, ignition on and off, trip start and end, fuel level or battery charge where available.
- FR-G4 **Automatic updates**: new readings update the vehicle's current odometer, engine hours and last known position, recalculate km-based due items (RUC, services), and create usage records from trips.
- FR-G5 **Manual and automatic data together**: every updatable fact stores its value, source (`manual`, `telematics`, `import`), who or which device set it, and when.
  - The reading with the newest **event time** (not arrival time) wins, subject to the rules in FR-G2b.
  - An odometer reading lower than the previous one is rejected and logged (FR-V3a).
  - A manual value can be marked as an override; it stays until a newer telematics reading arrives or the override is removed.
  - The vehicle page shows the source and time next to each value.
- FR-G6 Raw telematics messages are stored for 90 days for troubleshooting; processed readings are kept long term in time-series tables.
- FR-G7 **Vehicle simulator**: generates live vehicle data so the demo works without real hardware.
  - Each simulated vehicle follows a route stored in the repository (GeoJSON road routes in Auckland, Tauranga and Sydney), with realistic speed, stops, ignition on and off, and parking periods.
  - It produces position every 5 seconds while moving (configurable), and odometer, engine hours and fuel or battery level that change consistently with the distance driven.
  - **It sends its data through the same webhook endpoint, adapter and HMAC signing as a real provider.** The rest of the system cannot tell the difference, so the demo exercises the real ingestion path.
  - Runs as a separate background service. Controls: the Super Admin starts or stops it globally and sets the speed factor (e.g. 10x); an Org Admin switches it on for their organisation and chooses which vehicles are simulated.
  - Simulation is reproducible from a seed, so tests can replay the same trips.
  - To stay within free hosting limits it runs only while at least one dashboard map is open (or on a schedule), and stops when idle.
- FR-G9 **Real-time push**: after a reading is processed, the server pushes the update to connected browsers with SignalR (WebSockets, with fallback). Each organisation is a SignalR group. **The server adds a connection to its group from the signed-in user's token**; the client cannot choose or name a group. Messages are throttled to at most one per vehicle per second.
- FR-G10 **Storage**: the latest state of each vehicle is kept in `vehicle_live_state` (one row per vehicle, updated in place). Position history is stored sampled (at most one point every 30 seconds while moving, plus every trip start and end) to keep the free database small.
- FR-G8 Integration status page: last message per device, error count, and the latest errors.

### 4.11 System logs
- FR-L1 **Audit log**: every create, update and delete on business data records who, when, which entity, and the changed fields with old and new values. Written automatically by an EF Core interceptor, not by hand in each feature.
  - **Business data:** every entity, except a short list kept in one place: the log tables themselves and refresh tokens (sessions, which the security log covers). An architecture test fails any entity that is on neither the audited side nor that list, so a new entity is audited unless it is listed on purpose.
  - **Each row:** when (UTC), the action (created, updated, deleted), the entity type and ID, the acting user by ID (none for a background job or seed data), and the changed fields with old and new values: a create records the new values, a delete the old ones. A password hash or token hash is listed as changed with no old or new value, so the row shows that it changed and never holds it.
  - **Two tables, as for the security log.** A change to an organisation's own data (a tenant-owned entity) goes to `audit_log`, which is tenant-owned (section 7.1) and read through the tenant filter. A change to data that belongs to no organisation (organisations themselves, platform users, system roles and permissions) goes to `platform_audit_log`, which is not tenant-owned and only the Super Admin reads.
  - The rows are written in the same transaction as the change: no change is saved without its rows.
- FR-L2 **Security log**: sign-ins (success and failure), sign-outs, password changes, role and permission changes, with IP address and user agent.
  - **Events:** sign-in succeeded; sign-in refused (the request checks, no account with that email, an email found among both organisation users and platform users, wrong password, account not active, the password changed while signing in (FR-A3), the organisation suspended or cancelled, its subscription ended, or over the sign-in rate limit, FR-A1); refresh refused because the organisation is suspended or cancelled or its subscription has ended (FR-A2); sign-out; password changed; password change refused (the request checks, the signed-in account not found, a shared account, a wrong current password, or over the change-password rate limit, FR-A3). Role and permission changes are recorded when those features are built (FR-U1, the role editor in Release 3).
  - **Each row:** when (UTC), the event, the reason for a refusal as a code from a fixed list (one per refusal named above, never text from the request), the user when known (by ID), the client IP (the real client's, through our own proxy only), and the user agent as sent, cut to 512 characters. No row stores a password, token, hash, or the email sent with a request.
  - **Two tables, as for refresh tokens.** An event of an organisation user goes to `security_log`, which is tenant-owned (section 7.1): written inside that organisation's tenant scope (for a sign-in, `TenantScope.For` the organisation of the account found), and read through the tenant filter, so an Org Admin sees only their own organisation's rows (FR-L5). An event with no organisation goes to `platform_security_log`, which is not tenant-owned and only the Super Admin reads: platform users' own events, and the sign-in refusals that come before an account is known or match no single account: the request checks, the rate limit, no account with that email, and an email found in both tables.
  - **Rate-limit refusals:** of the refusals by one rate limit for one key in one window, only the first is recorded, so requests over a limit add at most one row per key and window and stay cheap to refuse. The key may hold the email, which no row stores, so what was already recorded is kept in memory beside the limiter, per API instance, as the limits themselves are.
  - **Untrusted text:** the user agent is shown only as plain text (never as HTML) and is escaped in the CSV export as OWASP recommends for formula injection (a leading `=`, `+`, `-`, `@`, tab or carriage return) (FR-L5).
  - **No new signal:** writing a row must not make a sign-in's answer, or its timing, differ between refusal reasons (FR-A1 does not reveal whether an email exists). The one refusal with its own answer is a suspended organisation, which comes only after the right password (FR-A1); its row goes to that organisation's `security_log`, as the account is known.
  - A password-changed row is written in the same transaction as the change; a refusal row is written apart from that transaction, so a rollback does not lose it.
- FR-L3 **Integration log**: telematics messages received, processed, rejected, with reasons.
- FR-L4 **Application log**: structured logs with Serilog, with a correlation ID per request; sent to the console (collected by Azure Container Apps) and searchable there.
- FR-L5 Log screens: the Super Admin sees all logs; Org Admins see their own organisation's audit, security and integration logs. Filters by date, user, entity and action; export to CSV.
- FR-L6 Logs are append-only. Retention: audit and security logs 1 year, integration logs 90 days (configurable as system parameters).

### 4.12 Announcements
Platform-wide notices from the Super Admin, for example a new NZTA rule on warrant of fitness frequency.

- FR-N1 The Super Admin has an Announcements module: create, edit, preview, publish, unpublish and archive announcements.
- FR-N2 Fields: title, summary (one line), body (Markdown, rendered safely), category (from the data dictionary, e.g. Regulation change, System update, Maintenance), importance (normal, important), related jurisdictions (optional, e.g. `NZ`, `AU-NSW`), external link (optional, e.g. the NZTA page), attachments (optional), publish at, expire at, pinned.
- FR-N3 Status: draft, scheduled (publish at is in the future), published, expired, archived. Scheduled and expired states change automatically.
- FR-N4 Audience: all users by default. Optional filters by role and by jurisdiction, so an NSW-only rule change can be shown only to organisations in NSW.
- FR-N5 Every dashboard shows an Announcements card with the **latest three** published announcements: pinned first, then newest. Each line shows the category tag, title and date, with a dot for unread. An important unread announcement is also shown as a one-line banner above the card until it is read.
- FR-N6 Clicking a title opens a dialog with the full announcement (Markdown body, link, attachments). Opening it marks it as read for that user.
- FR-N7 A "View all" link opens an announcement list page with search and category filter, available to every role.
- FR-N8 The header notification bell includes unread announcements.
- FR-N9 Seed data includes one example: the NZ light vehicle inspection changes from 1 November 2026.
- (Later) Org Admins may publish announcements to their own organisation only.

### 4.13 Reports (placeholder)
- FR-P1 A Reports menu and page exist for every role, listing planned reports (fleet compliance summary, overdue list, subscription summary).
- FR-P2 The Generate button shows "Coming soon". The `report_job` table is created now so the feature can be added later.

### 4.14 System settings
- FR-S1 Data dictionary management (Super Admin), see section 8.3.
- FR-S2 System parameters (Super Admin) and organisation settings (Org Admin), see section 8.3.

## 5. Non-functional requirements

- NFR-1 Responsive: usable on a phone (360 px wide), tablet and desktop. Sidebar collapses to a drawer on small screens; tables switch to card lists on phones.
- NFR-2 Light and dark themes, following the system setting by default, with a switch in the header; the choice is remembered.
- NFR-3 Consistent look across all pages: shared layout, page header, list, form and detail components.
- NFR-4 Accessibility basics: keyboard navigation, labels on form fields, enough colour contrast in both themes.
- NFR-5 Security: tenant isolation as in section 7.1; permission checks on every endpoint; input validation on both sides; no secrets in the repository.
- NFR-6 Code is simple and readable. Complex logic (the compliance engine, date calculations, tenant filtering, menu building) carries comments that explain the reasoning, not just what the line does.
- NFR-7 Every rule has unit tests built from the published rule text, including edge cases.
- NFR-8 **Large fleets**: lists use server-side paging, sorting and filtering. Target: dashboard and vehicle list respond within 2 seconds for an organisation with 10,000 vehicles (seed script provided for load testing). Due items are calculated incrementally, not for the whole fleet on every request.
- NFR-9 **Ready for other countries**: all UI text goes through vue-i18n (English only at first); dates, numbers and currency are formatted by locale; each organisation has a time zone and currency.
- NFR-9a **Dates and times are two different things.**
  - Calendar dates (certificate expiry, first registration, rule effective dates, licence expiry) are stored as `date`, with no time and no time zone.
  - Events (telematics readings, sign-ins, audit entries) are stored as UTC timestamps (`timestamptz`).
  - "Today" for due dates is the current date in the organisation's time zone, worked out once and passed to the engine as the evaluation date. A test covers the hours around midnight in Auckland and Sydney.
- NFR-10 **Mobile**: the web app is a Progressive Web App (installable on a phone home screen, app icon, splash screen, offline page). Field users can add odometer readings and costs from a phone, with a photo of the receipt from the camera.
- NFR-11 The whole stack runs locally with one command (`docker compose up`), and the front end can also run alone against mock data.

## 6. Front end

### 6.1 Stack

| Area | Choice | Why |
|---|---|---|
| Framework | Vue 3, Composition API, `<script setup>`, TypeScript | Required; typed and concise |
| Build | Vite | Fast dev server and builds |
| UI library | Naive UI | Written in TypeScript, built-in light and dark themes with theme overrides, full set of admin components, tree-shakable |
| Router | Vue Router 4 | Route guards, dynamic routes from the menu tree |
| State | Pinia (+ pinia-plugin-persistedstate for theme and settings) | Simple typed stores |
| HTTP | Axios with interceptors | Token refresh, error handling in one place |
| Charts | ECharts via vue-echarts | Works with both themes |
| Maps | Leaflet via vue-leaflet, with marker clustering | Free, light, works on phones; light and dark map tiles |
| Real time | @microsoft/signalr client | Matches the ASP.NET Core SignalR hub; automatic reconnect |
| Mock data | Mock Service Worker (MSW) | Mocks at the network level, so components and services do not change between mock and real mode |
| Utilities | VueUse (breakpoints, dark mode, storage) | Ready-made composables |
| Unit tests | Vitest + Vue Test Utils | Native to Vite |
| E2E tests | Playwright | Runs in CI against the built app |
| Lint and format | ESLint + Prettier | Consistent style |

(Alternative: Element Plus is more common in admin templates but weaker on phones. Naive UI is chosen for theming and TypeScript support.)

### 6.2 Structure (feature modules)

```
src/
  app/            app setup, router, plugins, global styles
  layouts/        AdminLayout (sidebar, header, breadcrumbs), BlankLayout (login)
  modules/        one folder per feature, each with its own pages, components, api, store, types, tests
    auth/  dashboard/  todos/  tenants/  users/  vehicles/  drivers/  maintenance/  costs/  usage/  telematics/  logs/
    classes/  rules/  announcements/  reports/  settings/  profile/
  shared/
    components/   PageHeader, DataTable (table on desktop, cards on phone), FormDrawer,
                  ConfirmButton, StatusTag, EmptyState, ChartCard, DictSelect
    composables/  useTable (paging, sorting, filters), useForm, usePermission, useDict, useBreakpoint
    directives/   v-permission
    api/          http client, error handling, typed endpoints
    utils/        dates (time zones), formatters
  mocks/          MSW handlers and seed data per module
```

### 6.3 Key behaviours
- **Routing**: static routes for login and errors; protected routes added at login from the menu tree returned by the back end. A route guard checks login and permission, and sends users to `/403` if not allowed.
- **Tokens**: the access token is kept in memory (Pinia) and sent in the `Authorization` header. The refresh token is set by the back end as an `HttpOnly`, `Secure`, `SameSite=Strict` cookie, so JavaScript cannot read it. On a 401 the Axios interceptor calls `/auth/refresh` once, queues other requests while it refreshes, then retries them. This avoids storing tokens in `localStorage`, where any injected script could read them. It works because the front end and the API are served from the same origin (see section 11).
- **Mock switch**: `VITE_USE_MOCK=true` starts MSW and serves mock data for every call; `false` calls the real API at `VITE_API_BASE_URL`. A small badge shows "Mock data" when mock mode is on. Mock handlers use the same TypeScript types as the real API.
- **Mock first, then API**: for a feature whose API is not built yet, its API contract (paths, request and response fields, errors) is written in this SPEC first. The front end is built on MSW mocks of that contract, with hand-written temporary types marked as such (`docs/frontend.md`); when the API is built, the types are generated from OpenAPI and the temporary types deleted. On the live site, calls to built endpoints go to the server and only calls to endpoints not built yet are mocked, except a resource listed whole (below). A page that uses any mocked call shows a banner: sample data, not yet connected to the server, changes are lost on reload.
- **Mocked calls on the live site**: one file in the front end lists the endpoints not built yet, by method and path (with the resources listed whole, below), and on the live site MSW handles only those. Auth endpoints (`/api/auth/...`) are never mocked there, nor are built endpoints, except those of a resource listed whole (below), and any request not listed goes to the server. Writes to a mocked endpoint stay in the browser's memory. When the list is empty, the live build starts no MSW and unregisters the service worker an earlier build registered. A test checks that the live build mocks only the listed endpoints.
  - **A resource only partly built** (some of its endpoints built, others only in a contract, or built ones extended by a contract, 7.2) is listed whole: every endpoint its contract names is mocked on the live site until its task builds them all, so a page never mixes the server's data with sample data. The list marks such a resource "not finished" and names what is still to build (endpoints, and fields, filters or sort a contract adds to a built one); only its API task, once it has built all of them, removes the resource from the list. The users resource is listed this way until the user management task.
  - **No stale entry:** a second test reads the committed API description (`backend/openapi.json`, kept current by its snapshot test), comparing paths by their segments with any parameter name matching any other. A listed endpoint must not be in it, unless it belongs to a resource listed whole; and every endpoint in it under a resource listed whole must be on the list, so no call of that resource reaches the server while the rest is mocked. So when an API task builds an endpoint, the test fails until the list is updated.
- **The mock-only Super Admin**: in mock mode (`VITE_USE_MOCK=true`) only, `superadmin@mock.fleetcheck.test` signs in with the public mock password, so the Super Admin's mock screens can be reached; it is not listed on the sign-in page. It is the one exception to FR-A4's "no fixed password for a platform user": it exists only in the front end's mock handlers, never in the API, the seed or the live build, and a test checks that the live build does not contain it.
- **Theme**: Naive UI theme provider driven by a Pinia store; follows `prefers-color-scheme` until the user picks a theme; ECharts theme follows it.
- **Responsive**: breakpoints from VueUse; `DataTable` renders a table on desktop and a card list on phones; forms open in a drawer that is full width on phones.

## 7. Back end

- ASP.NET Core Web API (.NET 10 LTS), EF Core with Npgsql.
- Layers: `Domain` (entities, compliance engine, rule packs; no references), `Application` (use cases, DTOs, validation with FluentValidation), `Infrastructure` (EF Core, migrations, jobs), `Api` (controllers, auth, OpenAPI).
- **Tenant isolation**: see 7.1.
- **Compliance engine**: pure functions of vehicle facts, records, rule pack and the evaluation date. No clock or database calls inside rules.
- Background jobs: daily recalculation of due items and to-dos, subscription expiry checks, deletion of old refresh tokens (FR-A2) (a hosted service).
- API documented with OpenAPI; the front end's TypeScript types are generated from it (until an endpoint is built, temporary types from its contract, 6.3).
- Errors returned as RFC 7807 problem details. A validation error (400) lists the fields in an `errors` object keyed by each field's path as the API description publishes it, in camelCase (`displayName`, `page`), the same whether the request's validator or the JSON reader refused the field, and with no `$.` prefix; a nested field is written `address.city`, an array item `items[0].name`.
- No string read from a request (a JSON body, the query string, a route value) may contain NUL (U+0000), passwords included: PostgreSQL's `text` and `jsonb` refuse it, so it would otherwise answer 500. Such a request gets 400 with the field named. It is refused in one place where requests are read, not by a check per field, so every endpoint is covered; checks on single fields stay as defence in depth. A password containing NUL set before this rule can no longer be used to sign in; an admin resets it (FR-U1).
- SignalR hub `/api/hubs/fleet` for live vehicle updates, authorised with the same access token; one group per organisation.
- The vehicle simulator runs as a separate hosted service (its own container in production) that calls the public webhook like an external provider.

### 7.1 Tenant isolation

A query filter alone is not enough. The rules:

1. **Where the tenant comes from.** The current tenant is read from the signed-in user's token (or, for webhooks, from the API key). A `tenantId` in a request body, query string or route is never trusted; DTOs do not carry it.
   **Exception: platform endpoints acting on one organisation.** The Super Admin writes rows of a chosen organisation, for example its status and its users' refresh tokens (FR-T1), its subscription, history and payments (FR-T2, FR-T3) and its shared accounts (FR-A4). Every Super Admin endpoint under `/api/platform/organisations/{organisationId}/...`, and only those, takes the organisation from the route, under these conditions: each needs a platform-only permission, which an organisation user can never hold (3.2); the organisation is loaded first, 404 if it does not exist; the work then runs inside that organisation's tenant scope (`TenantScope.For`), with the filter on; and every record ID in the request is loaded inside that scope, so a record of organisation X addressed under organisation Y gets 404. Tests show that an organisation user's token gets 403, that a record of X addressed under Y gets 404, and that the other organisation's rows are unchanged. Creating an organisation (FR-T5) has no organisation in its route yet: it creates the organisation, then creates its first Org Admin and first subscription inside `TenantScope.For` the new organisation, in the same transaction.
2. **Reads.** Every tenant-owned entity has `TenantId`, and an EF Core global query filter limits every query to the current tenant. The filter is switched off in two named places only, and an architecture test fails if `IgnoreQueryFilters` is used anywhere else: platform features used by the Super Admin, through one named method that is logged; and the sign-in lookup, which must search every organisation because the user names none: by email (FR-A1), returning only the account's ID, organisation, password hash and status; and by refresh-token hash (FR-A2), returning only the token's ID, user, organisation, family, expiry and whether it is revoked. Everything after the lookup (reading roles, rotating or revoking tokens) runs inside that organisation's tenant scope, with the filter on.
3. **Writes and links.** When a request refers to other records (vehicle, driver, device, user, class), the back end loads each one through the filtered context and rejects the request if any is not found. This stops an organisation linking its record to another organisation's vehicle by ID. `TenantId` is set on save from the current tenant, not copied from input.
4. **Everything that runs outside a web request.** Background jobs, the daily recalculation, CSV import and the telematics processor run with an explicit tenant context for each organisation they process. A job with no tenant context fails instead of reading everything.
5. **Files.** Attachment downloads check that the attachment belongs to the current tenant; storage paths include the tenant ID, and links are short-lived.
6. **Real time.** SignalR groups are assigned by the server from the token (FR-G9).
7. **Errors.** A record from another organisation returns 404, the same as a record that does not exist, so IDs cannot be probed.

**Acceptance tests (integration, against real PostgreSQL):** with organisation A signed in and using organisation B's IDs, each of the following fails and B's data is unchanged: read a vehicle; update a vehicle; add a compliance record to B's vehicle; assign B's driver or device to A's vehicle; download B's attachment; join B's SignalR group; send a webhook with A's key for B's device. A background job run for A does not touch B's rows.

### 7.2 API contracts for the mock screens

The contracts the mock screens are built on (6.3, mock first). Each endpoint below is mocked in the front end until its task builds it (`docs/iterations.md`); the task that builds it follows the contract here, or changes this section first. A contract holds only what its screens use: the list (paging, filters, sort), the detail, create, edit and the status actions. Part 2 (below) adds the vehicles list and detail, the Org Admin dashboard and to-dos.

**Conventions** (as `docs/backend.md`, Endpoints): JSON in camelCase; lists take `page` and `pageSize` (at most 100) and return `{ items, total, page, pageSize }`; errors are problem details (section 7), validation errors with `errors` keyed by field; a record not found, or of another organisation, is 404. In addition, for these contracts:
- **IDs** are UUID strings. **Calendar dates** are `YYYY-MM-DD` strings; **event times** are ISO 8601 UTC strings (NFR-9a).
- **Money** is a decimal string with two places (`"1234.50"`), never a JSON number, so no amount passes through floating point (FR-T3); a **rate** is a decimal string (`"0.15"` for 15% GST). Currency is an ISO 4217 code (`NZD`, `AUD`).
- **Updates** send the record's `rowVersion` as read; a changed record gets 409.
- **Refusals the screens tell apart** carry a stable `type` in their problem details, `urn:fleetcheck:problem:<code>`, which the front end turns into a message through i18n; the server's text is not shown for them. The codes: `row-changed` (409, the record changed since it was read), `user-limit-reached` (409, FR-U3), `last-org-admin` (409, an organisation always keeps one active Org Admin), `shared-account` (403, FR-A4). Any other refusal has no such `type`.
- **Requests** are read only for the fields their contract lists. Every other field is set by the server, and a field the caller sends that is not listed is ignored, never written.
- **Statuses and other fixed lists** are lower-case codes (`in_service`, `due_soon`); the front end shows them through i18n.
- **Temporary passwords** (FR-T5, FR-U1) are returned once, in the response that creates them, and never again; they are 16 characters, generated by the server, and never logged.
- A **sort** is `sort=<field>` or `sort=-<field>` (descending), from the fields each list names; another field gets 400 on `sort`.
- A **search** matches anywhere in the fields each list names, without case.

#### Organisations (Super Admin; `tenant:manage`; FR-T1, FR-T5; 7.1 rule 1, exception)

| Method and path | Request | Response |
|---|---|---|
| `GET /api/platform/organisations` | `page`, `pageSize`, `search` (code or trading name), `status`, `sort` (`code`, `tradingName`, `status`, `subscriptionEndDate`; default `code`) | List of organisation summaries |
| `GET /api/platform/organisations/{organisationId}` | | Organisation |
| `POST /api/platform/organisations` | The organisation's editable fields (below), and `firstAdmin`: `email`, `displayName` | 201: `{ organisation, firstAdmin: { id, email, displayName, temporaryPassword } }` |
| `PUT /api/platform/organisations/{organisationId}` | The organisation's editable fields and `rowVersion` | Organisation |
| `POST /api/platform/organisations/{organisationId}/status` | `status` (`trial`, `active`, `suspended`, `cancelled`), `reason` (optional, at most 500 characters), `rowVersion` | Organisation |

- **Organisation summary:** `id`, `code`, `tradingName`, `status`, `jurisdictionCode`, `activeUserCount`, `userLimit`, `subscriptionEndDate` (null when the subscription does not end).
- **Organisation:** `id`, `code` (`FC-0001`, generated, never sent), `tradingName` and `legalName` (each 1 to 200 characters), `nzbn` (null or 13 digits), `gstNumber` (null or at most 20 characters), `jurisdictionCode` (a country or state from the jurisdiction tree, FR-J1, such as `NZ` or `AU-NSW`; it gives the country and region), `timeZone` (an IANA name such as `Pacific/Auckland`), `currency`, `status`, `internalNotes` (at most 2000 characters), `primaryContact` (`name`, `email`, `phone`), `billingEmail`, `physicalAddress` and `postalAddress` (each `line1`, `line2`, `city`, `region`, `postcode`, `country`; `postalAddress` is null when the postal address is the physical one, and the screens show it as such; Hugo, 2026-12-09), `rowVersion`.
- **The organisation's editable fields** are `tradingName`, `legalName`, `nzbn`, `gstNumber`, `jurisdictionCode`, `timeZone`, `currency`, `internalNotes`, `primaryContact`, `billingEmail`, `physicalAddress` and `postalAddress`. `id`, `code` and `status` are set by the server: a request is read only for the fields its row in the table names, and any other field it carries is ignored. The status changes only through `/status`, which, when suspending or cancelling, revokes the users' refresh tokens (FR-T1).
- **Choices in the demo release** (Hugo, 2026-12-10): `jurisdictionCode` is `NZ` or `AU-NSW`, the jurisdictions with rule packs (section 9); `timeZone` is `Pacific/Auckland`, `Pacific/Chatham` or `Australia/Sydney`; `currency` is `NZD` or `AUD`. Choosing a jurisdiction on the create and edit screens fills in its time zone and currency (`NZ`: `Pacific/Auckland`, `NZD`; `AU-NSW`: `Australia/Sydney`, `AUD`), which can still be changed to another choice. Any other value gets 400 on its field.
- **Required fields and lengths** (Hugo, 2026-12-10), beyond those given with the Organisation above: `primaryContact.name` (1 to 200 characters) and `primaryContact.email` and `billingEmail` (each a valid email, at most 254 characters) are required, and `primaryContact.phone` is null or at most 30 characters, as for users. In an address, `line1`, `city`, `postcode` and `country` are required; `line1`, `line2`, `city` and `region` are each at most 100 characters, `line2` and `region` may be null, and `postcode` is at most 10 characters. `country` is `NZ` or `AU`, and the screens fill it in from the jurisdiction. `physicalAddress` is required. `firstAdmin.displayName` is 1 to 200 characters and `firstAdmin.email` is required, a valid email and at most 254 characters, as for users. Every text field of the request, `firstAdmin`'s included and those given with the Organisation above, is trimmed before its checks, except the codes (`jurisdictionCode`, `timeZone`, `currency` and an address's `country`), which must match a choice exactly (Hugo, 2026-12-10): a blank optional field is stored as null, and a blank required field counts as missing. The physical address's `country` must be the jurisdiction's country (`NZ` for `NZ`, `AU` for `AU-NSW`); the postal address may be in either. A missing, too long or invalid field (an email that is not valid, another country) gets 400 on that field, by its path (`physicalAddress.line1`, or `physicalAddress` when the address is missing; Hugo, 2026-12-10).
- **Creating** sets the status to `trial`, and creates the first Org Admin (must change password, FR-A1) and the first subscription with the defaults (FR-T2), in one transaction (FR-T5). The first Org Admin's email follows the email rules of 3.2 and FR-A4; an email already used gets 400 on `firstAdmin.email`.
- **Status:** any status may be set from any other; setting the one it already has is 400 on `status`. Suspending or cancelling revokes the users' refresh tokens (FR-T1). The reason goes to the audit log.

#### Users of the own organisation (Org Admin; `user:read`, `user:write`; FR-U1 to FR-U3, FR-A4)

`GET /api/users`, `GET /api/users/{id}` and `PUT /api/users/{id}` exist (I1); this contract extends them.

| Method and path | Request | Response |
|---|---|---|
| `GET /api/users` | `page`, `pageSize`, `search` (name or email), `status`, `role`, `sort` (`displayName`, `email`, `lastSignedInAt`; default `displayName`) | List of users |
| `GET /api/users/{id}` | | User |
| `POST /api/users` | `email`, `displayName`, `phone`, `jobTitle`, `roles` | 201: `{ user, temporaryPassword }` |
| `PUT /api/users/{id}` | `displayName`, `phone`, `jobTitle`, `roles`, `rowVersion` | User |
| `POST /api/users/{id}/disable` | `rowVersion` | User |
| `POST /api/users/{id}/enable` | `rowVersion` | User |
| `POST /api/users/{id}/reset-password` | `rowVersion` | `{ user, temporaryPassword }` |

- **User:** `id`, `email`, `displayName`, `phone` (null or at most 30 characters), `jobTitle` (null or at most 100 characters), `status` (`active`, `disabled`), `roles` (codes: `org_admin`, `org_user`), `isShared` (FR-A4; `isDemo` until the user management task renames it), `mustChangePassword`, `lastSignedInAt` (null until the first sign-in), `disabledAt` (null when active), `rowVersion`. The email is set when the user is created and not changed here.
- `roles` holds at least one organisation role; a platform role gets 400 on `roles` (FR-U2).
- **The user limit** (FR-U3): creating or enabling a user when the active users already reach the limit gets 409 with problem details saying so; both lock the organisation's row.
- **Shared accounts** (FR-A4): changing, disabling, enabling, re-roling or resetting a shared account gets 403; a shared Org Admin's `email` must be on the test domain, or 400 on `email`.
- **An email already used**, in any organisation or by a platform user (3.2), gets 400 on `email`, "already used". This tells a non-shared Org Admin that the email exists somewhere; that is accepted (Hugo, 2026-12-08): they are a customer's administrator, not the public, and the shared Org Admins, whose password is public, can only set emails on the test domain (FR-A4), so the public cannot probe real emails this way. That holds only in this order: for a shared Org Admin the test-domain check runs first, and an email it refuses is never looked up for uniqueness, so an off-domain email gets the test-domain answer whether or not it exists. The build tests it: a shared Org Admin sends an off-domain email used in another organisation (or by a platform user) and one used nowhere, and both get the same test-domain answer.
- **An organisation always keeps at least one active Org Admin.** Disabling its last active Org Admin, or removing the `org_admin` role from them, gets 409 with problem details saying so. The check and the change run under the organisation's row lock, the same lock as the user limit, so two admins disabling each other at once cannot both succeed.
- An Org Admin cannot disable themselves or remove their own `org_admin` role (400).
- The Super Admin's endpoints for platform users and for shared accounts of any organisation come with the user management task, written here first.

#### Subscription and payments (FR-T2 to FR-T4)

Super Admin, `tenant:manage`, under one organisation (7.1 rule 1, exception):

| Method and path | Request | Response |
|---|---|---|
| `GET /api/platform/organisations/{organisationId}/subscription` | | Subscription |
| `PUT /api/platform/organisations/{organisationId}/subscription` | The subscription's editable fields (below), `reason` (required, at most 500 characters), `rowVersion` | Subscription |
| `GET /api/platform/organisations/{organisationId}/subscription/history` | `page`, `pageSize` | List of history rows, newest first |
| `GET /api/platform/organisations/{organisationId}/payments` | `page`, `pageSize` | List of payments, newest first |
| `POST /api/platform/organisations/{organisationId}/payments` | The payment's editable fields (below) | 201: Payment |
| `POST /api/platform/organisations/{organisationId}/payments/{paymentId}/refunds` | `dateRefunded`, `amount`, `gstAmount`, `reference`, `reason` | 201: Payment (the refund) |

Org Admin, read only, their own organisation (`subscription:read`, a new organisation permission held by the Org Admin):

| Method and path | Response |
|---|---|
| `GET /api/subscription` | Subscription |
| `GET /api/subscription/history` | List of history rows, without `changedBy` |
| `GET /api/subscription/payments` | List of payments, without `recordedBy` |

The Org Admin's history rows and payments leave out who on the platform changed or recorded them (Hugo, 2026-12-08): no platform user's name or ID reaches an organisation, or the public through the shared accounts (FR-A4). Only the Super Admin's endpoints carry `changedBy` and `recordedBy`.

- **Subscription:** `planName`, `startDate`, `endDate` (null: does not end), `billingCycle` (`monthly`, `annual`), `userLimit`, `vehicleLimit`, `unitPrice` (excluding GST, per vehicle per month), `gstRate`, `currency`, `autoRenew`, `activeUserCount`, `vehicleCount`, `ended` (true from the day after `endDate`, FR-T4), `rowVersion`.
- **The subscription's editable fields** are `planName`, `startDate`, `endDate`, `billingCycle`, `userLimit`, `vehicleLimit`, `unitPrice`, `gstRate`, `currency` and `autoRenew`; `activeUserCount`, `vehicleCount` and `ended` are worked out by the server.
- **The payment's editable fields** are `dateReceived`, `amount`, `gstAmount`, `currency`, `method`, `reference`, `invoiceNumber`, `periodFrom` and `periodTo`. `id`, `kind`, `status`, `refundOf`, `refundedAmount`, `recordedBy` and `recordedAt` are set by the server: `POST .../payments` always makes a payment (`kind` `payment`), and a refund is made only through `.../payments/{paymentId}/refunds`, which loads that payment inside the organisation's scope (7.1 rule 3) and checks the amount left. `{paymentId}` must be a row of `kind` `payment`: a refund's ID gets 404, the same as an ID that is not found, so a refund is never refunded. A refund's `refundOf` is always the payment in its route.
- **History row:** `id`, `effectiveFrom`, `effectiveTo` (null for the current row), the subscription's fields as they were, `changedBy` (`{ id, displayName }`), `changedAt`, `reason`.
- **Payment:** `id`, `kind` (`payment`, `refund`), `dateReceived` (for a refund, the date refunded), `amount` (including GST, positive), `gstAmount` (at most `amount`), `currency`, `method` (`bank_transfer`, `card`, `cash`, `other`; a dictionary later, 8.3), `reference`, `invoiceNumber`, `periodFrom`, `periodTo` (the period covered), `status` (`received`, `refunded`; a payment is `refunded` once its refunds reach its amount), `refundOf` (the payment's ID, for a refund), `refundedAmount` (for a payment, the sum of its refunds), `recordedBy` (`{ id, displayName }`), `recordedAt`.
- A refund larger than what is left of its payment gets 400 on `amount` (FR-T3). Payments and refunds are never changed or deleted.

#### Vehicles, read (FR-V0, FR-V1, FR-V7, FR-V9, FR-C2, FR-C3, FR-C3a; `vehicle:read`)

| Method and path | Request | Response |
|---|---|---|
| `GET /api/vehicles` | `page`, `pageSize`, `search` (plate, make or model), `assetType`, `operationalStatus`, `complianceStatus`, `reviewStatus`, `notRoadLegal` (`true`), `assignedToMe` (`true`), `sort` (`plate`, `nextDueDate`, `complianceStatus`; default `plate`) | List of vehicle summaries |
| `GET /api/vehicles/{id}` | | Vehicle |

- **Vehicle summary:** `id`, `plate`, `assetType` (`vehicle`, `trailer`, `plant`), `make`, `model`, `year`, `jurisdictionCode`, `className`, `operationalStatus` (`in_service`, `off_road`, `archived`), `complianceStatus` (`ok`, `due_soon`, `overdue`, `unknown`), `reviewStatus` (`clear`, `needs_review`), `notRoadLegal` (FR-V7, worked out by the server), `nextDue` (the due item that falls due first: `obligationName`, `status`, `dueDate`, `dueOdometerKm`; or null), `assignedUsers` (`[{ id, displayName }]`), `assignedToMe`.
- **Vehicle:** the summary's fields, and `vin`, `use` (`private`, `rental`, `commercial`), `gvmKg`, `fuelType`, `firstRegisteredNz`, `firstRegisteredAnywhere`, `driver` (`{ id, name }` or null), `odometer` (`{ readingKm, source, recordedAt }` or null; `source` is `manual`, `telematics` or `import`, FR-G5), `extraAttributes` (an object, 8.4), `dueItems`, `rowVersion`.
- **Due item:** `id`, `obligationCode`, `obligationName`, `status` (`overdue`, `due_soon`, `ok`, `not_applicable`, `missing_data`), `dueDate`, `dueOdometerKm`, `dueEngineHours` (each null when the item has no such limit; never combined, FR-C3a), `reason` (plain language), `missingFact` (the fact to enter, for `missing_data`; otherwise null), `rule` (`{ code, version, sourceUrl, sourceCheckedOn }`), `provisional` (true while the vehicle needs review, FR-C6).
- `nextDueDate` sorts by the summary's `nextDue.dueDate`, with vehicles that have none last.
- An Org User reads every vehicle of the organisation; only the vehicles assigned to them take their records (3.3; Hugo, 2026-12-09). `assignedToMe` tells the screen which.

#### Organisation dashboard (Org Admin and Org User; `dashboard:read`; 4.7)

| Method and path | Response |
|---|---|
| `GET /api/dashboard` | The organisation dashboard (Org Admin), or My dashboard (Org User) |

- **Response:** `needsReviewCount`; `complianceCounts` (`ok`, `dueSoon`, `overdue`, `unknown`); `notRoadLegalCount`; `dueByObligation` (`[{ obligationCode, obligationName, dueSoon, overdue }]`); `vehiclesByClass` (`[{ className, count }]`); `next30Days` (`[{ date, vehicleId, plate, obligationName, status }]`, by date, from the organisation's today, `IBusinessDate`); `subscription` (`planName`, `endDate`, `activeUserCount`, `userLimit`, `vehicleCount`, `vehicleLimit`).
- Archived vehicles are left out of every count and list.
- **Who gets what** (Hugo, 2026-12-09): an Org Admin gets the whole organisation. An Org User gets the same response with every count and list covering only the vehicles assigned to them (4.7, My dashboard). `subscription` is filled only for a caller with `subscription:read` (the Org Admin) and is null otherwise, so an Org User never sees the subscription (3.3). A platform user belongs to no organisation and gets 403. Tests: an Org User's token gets only its assigned vehicles' counts and `subscription` null; a platform user's token gets 403.
- The dashboard's to-do lists ("to-dos and recently done", 4.7) come from `GET /api/todos` (below).
- Not in this response, being later features: costs this month (Release 2), vehicles not reporting telematics and the live map (I5), announcements (Release 2). The Super Admin's platform dashboard gets its contract with its own task.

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
- The Org Admin sees and closes every to-do of the organisation. An Org User sees and closes the to-dos of their assigned vehicles and those assigned to them (3.3, "My to-dos"); any other gets 404.
- Closing a to-do with a stale `rowVersion`, or one that is no longer open, gets 409 `row-changed` (a to-do closed since it was read has a new `rowVersion`). A to-do from a due item closes itself when a record meets the obligation (FR-R3); closing it by hand is allowed too.
- The Super Admin's platform to-dos (FR-R1, subscriptions ending) come with the subscription task.

## 8. Database design

PostgreSQL on Neon. Conventions:
- Primary keys are UUIDs; tables and columns in `snake_case`.
- Every table has `created_at`, `created_by`, `updated_at`, `updated_by`.
- No physical delete of business data: records are archived with a status; there is no generic soft-delete column (`docs/database.md`).
- Tenant-owned tables have `tenant_id` with an index.
- Optimistic concurrency with a row version column.
- Extensible attributes in `jsonb` columns, validated against a schema stored with the vehicle class.

### 8.1 Main tables

| Area | Tables |
|---|---|
| Platform | `tenant` |
| Subscriptions (tenant-owned, FR-T2, FR-T3) | `subscription`, `subscription_history`, `subscription_payment` |
| Identity and RBAC | `app_user`, `platform_user`, `role`, `permission`, `role_permission`, `user_role`, `platform_user_role`, `menu`, `refresh_token`, `platform_refresh_token` |
| Reference data | `jurisdiction` (tree), `dict_type`, `dict_item`, `system_parameter`, `tenant_setting` |
| Vehicle classes | `vehicle_class_default` (per jurisdiction), `vehicle_class` (per tenant, with `source_default_id` and `is_customised`) |
| Rules | `obligation_type`, `rule_pack` (per jurisdiction), `rule_version` (effective dates, parameters as `jsonb`), `rule_relation` (replaces, exclusive group) |
| Fleet | `vehicle` (with `operational_status`; compliance and review status are calculated), `driver`, `vehicle_assignment`, `compliance_record`, `odometer_reading`, `attachment`, `rule_review` (conflict, decision, reason, decided by and at), later `meter_change_event` |
| Results and work | `due_item`, `todo`, `notification` |
| Maintenance, costs, usage | `service_schedule`, `maintenance_record`, `cost_entry`, `usage_record` |
| Telematics | `telematics_provider`, `telematics_device`, `device_vehicle_link`, `telematics_raw_message` (unique on provider, device and event ID), `vehicle_live_state` (latest state per vehicle), `vehicle_position` (sampled time series), `vehicle_reading` (odometer, engine hours; time series), `trip`, `geocode_cache` |
| Simulator | `sim_route` (GeoJSON), `sim_vehicle` (vehicle, route, seed, enabled) |
| Logs | `audit_log`, `platform_audit_log`, `security_log`, `platform_security_log`, `integration_log` |
| Announcements | `announcement`, `announcement_audience` (role and jurisdiction filters), `announcement_read` (user, read at) |
| Later | `report_job` |

### 8.2 Vehicle classes: defaults plus organisation copies
This is the "default parameters that each organisation adjusts" requirement.
1. `vehicle_class_default` holds the platform's classes per jurisdiction.
2. When an organisation is created, each default for its jurisdiction is copied into `vehicle_class` with `source_default_id`.
3. An organisation edits only its own copy; `is_customised` turns true.
4. When a default changes, uncustomised copies are updated automatically; customised copies are flagged so the Org Admin can compare and decide.
This keeps each organisation's data independent, makes queries simple (no merging at read time), and still lets the platform roll out improvements.

### 8.3 Data dictionary or something better?
A single data dictionary for everything is simple but loses type safety and relationships. The design uses three tools, each for what it does best:

| Kind of data | Where | Examples |
|---|---|---|
| Simple lists of values shown in drop-downs | Data dictionary: `dict_type` + `dict_item` (code, label, sort order, active, optional `jsonb` extra) | Fuel types, vehicle use, payment methods, licence classes, to-do priorities |
| Settings with one value | `system_parameter` (key, typed value as `jsonb`, description) and `tenant_setting` (per organisation override) | Reminder thresholds, token lifetimes, default page size, shared accounts switched on |
| Business data with rules and relationships | Proper tables | Jurisdictions, vehicle classes, obligation types, rule versions, subscription plans |

The front end loads dictionaries once through `useDict` and caches them; `DictSelect` renders a drop-down from a dictionary type code. Codes, not labels, are stored in business tables.

### 8.4 Extra vehicle attributes
Different classes need different fields (seats for a bus, lift capacity for a forklift). Each vehicle class stores a small JSON schema for its extra attributes; `vehicle.extra_attributes` (`jsonb`) is validated against it on the back end, and the front end renders the extra fields from the same schema. This avoids an entity-attribute-value table and keeps queries simple.

## 9. Rule packs

### 9.0 New Zealand

Based on the light vehicle inspection changes that took effect from 1 November 2026. Each rule cites its source in code comments and tests, and must be checked against NZTA before real use.

Transition: the new intervals apply from the first inspection on or after 1 November 2026 (or 1 November 2027 for phase 2). A WoF issued before the change keeps the expiry date on its label (FR-C4a).

| Rule | Applies to | Calculation |
|---|---|---|
| WoF, new vehicle | Light vehicle first registered on or after 1 Nov 2026 | Second WoF due 4 years after first registration |
| WoF, 4 to 14 years, phase 1 | Light vehicle aged 4 to 14, registered on or after 1 Nov 2019 | Every 2 years from 1 Nov 2026 |
| WoF, 4 to 14 years, phase 2 | Light vehicle aged 4 to 14, registered on or after 1 Nov 2013 | Annual until 1 Nov 2027, then every 2 years |
| WoF, over 14 years | Light vehicle older than 14 years | Annual |
| WoF, pre-2000 | Light vehicle first registered before 1 Jan 2000 | Annual |
| CoF A, rental | Light rental vehicle | Annual |
| Rego | All registered vehicles | Licence expiry date entered by the user |
| RUC | Diesel vehicles and EVs | Due when the odometer reaches the RUC licence end reading |
| CoF, heavy | GVM over 3,500 kg | Interval is a rule parameter (to be confirmed against NZTA) |
| Driver licence | Drivers | Licence expiry date |

### 9.1 Australia, New South Wales rule pack

Included to show that rules differ by state and that a state inherits from its country. Simplified for the demo; each rule must be checked against Transport for NSW and the National Heavy Vehicle Regulator before real use.

| Rule | Applies to | Calculation |
|---|---|---|
| Registration | All registered vehicles | Registration expiry date entered by the user (3, 6 or 12 month terms) |
| Safety check (eSafety check, formerly pink slip) | Light vehicles more than 5 years old, except public passenger vehicles | A safety inspection report is needed to renew registration. It is valid for 6 months from issue and must be used to renew within that time. Due date = registration expiry; the check counts as met if a report was issued in the 6 months before the renewal. Whether a check is needed is confirmed by the renewal notice, so the user can mark it as not required |
| Heavy vehicle inspection | Heavy vehicles (GVM over 4.5 t) | Interval as a rule parameter (to be confirmed) |
| Driver licence | Drivers | Licence expiry date |

The product reminds users 6 weeks before registration expiry to book the safety check. That 6 weeks is a reminder setting of the product (organisation setting), not a legal rule, and is kept separate from the 6-month validity in the rule.

The AU country level holds shared defaults (vehicle classes based on national categories); NSW overrides what is different. Adding another state means adding a rule pack and, if needed, class overrides.

Edge cases to test: exactly 4 or 14 years old; missing first registration date; imported vehicle with an earlier overseas registration; record entered before a rule change (expiry kept, FR-C4a); RUC vehicle with no odometer readings; time zones around midnight; NSW safety report older than 6 months at renewal; public passenger vehicle excluded.

## 10. Testing

| Level | Tools | What |
|---|---|---|
| Back-end unit | xUnit (its built-in asserts) | Rule engine and every rule, validation, permission mapping, telematics adapters, odometer conflict rules (newer wins, lower rejected, manual override), simulator (same seed gives the same trip; odometer only increases), vehicle state (moving, idle, parked, offline) |
| Architecture | NetArchTest | Layer dependencies; rules only in Domain; controllers do not use DbContext directly |
| Back-end integration | xUnit, WebApplicationFactory, Testcontainers (PostgreSQL) | API endpoints, auth, tenant isolation acceptance tests (7.1), migrations, webhook signature, timestamp window, duplicate and late events (FR-G2b), SignalR: a user receives only their own organisation's vehicles |
| Front-end unit | Vitest, Vue Test Utils | Shared components, composables, stores, permission directive, router guard |
| End to end (system) | Playwright | Login per role, menus per role, announcement dialog, add a vehicle and see its due items, close a to-do, theme switch, phone viewport |

xUnit's built-in asserts are used instead of FluentAssertions: from version 8, FluentAssertions needs a paid licence for commercial use.

Coverage target: 80% for the Domain project; key paths covered elsewhere.

## 11. Deployment and CI/CD

| Part | Service |
|---|---|
| Database | Neon PostgreSQL, free plan. Separate branches for `main` and pull-request previews |
| Back end | Azure Container Apps (consumption plan, monthly free grant, scale to zero) |
| Front end | Azure Container Apps, Nginx container that serves the built Vue app and forwards `/api/*` to the back end (see 11.1) |
| Images | GitHub Container Registry (`ghcr.io`), public images built from the public repository |
| Secrets | GitHub Actions secrets and Azure Container Apps secrets; never in the repository |
| Azure login from CI | OpenID Connect (federated credentials), so no Azure password is stored in GitHub |

### 11.1 How the front end talks to the back end

The Vue app is a static site. It is served by an **Nginx container** that also acts as a reverse proxy:

```
Browser --https--> Nginx container (public ingress)
                     /          -> static files (index.html, js, css), SPA fallback to index.html
                     /api/*     -> back-end container (internal ingress only, not reachable from the internet)
                     /api/hubs/* -> back-end SignalR hub (WebSocket upgrade passed through)
```

Nginx must pass WebSocket upgrades for `/api/hubs/` (`proxy_http_version 1.1`, `Upgrade` and `Connection` headers, longer read timeout). The webhook path `/api/telematics/` is the only API path meant for external systems.

Why this design:
- **Same origin.** The browser sees one domain for the app and the API, so the `HttpOnly` refresh-token cookie with `SameSite=Strict` works, and no CORS setup is needed.
- **The API is not exposed.** The back end uses internal ingress in the Container Apps environment; only Nginx can reach it.
- **One place for web settings**: gzip, long cache headers for hashed assets, no cache for `index.html`, security headers (Content-Security-Policy, X-Frame-Options, Referrer-Policy).

Why not Azure Static Web Apps: on the free plan the static site and the API would be on different domains. A refresh-token cookie would then be a third-party cookie, which browsers increasingly block, and the API would have to be public with CORS. Linking a back end to Static Web Apps needs the paid plan.

In local development, Vite's dev server proxies `/api` to the local back end in the same way, and Docker Compose runs the same Nginx image.

### 11.2 Pipelines (GitHub Actions)
1. **Pull request**: lint, type check, unit tests (back end and front end), architecture tests, integration tests with Testcontainers, build both images. Results shown on the PR.
2. **Merge to main**: all of the above, push images to `ghcr.io` tagged with the commit SHA, run EF Core migrations against Neon (migration bundle), deploy to Azure Container Apps, then run Playwright smoke tests against the live URL.
3. **Nightly**: full Playwright suite against the live demo.

Notes: map tiles come from a free tile provider with attribution shown (OpenStreetMap-based tiles; the public OpenStreetMap tile servers are only for light use, so a free-tier tile provider key may be needed). Reverse geocoding results are cached. With scale to zero, the first request after idle is slow (both Container Apps and Neon wake up). The demo login page should say so. Check the current free limits of Neon and Azure before going live.

## 12. How the agents are kept on track

1. This `SPEC.md` and `CLAUDE.md` (conventions, layer rules, testing rules, definition of done) are written before any code.
2. Work is split into small slices (one requirement at a time). Each slice starts with tests from the spec.
3. Architecture tests, tenant-isolation tests and lint rules fail the build if an agent breaks a convention.
4. Every change is reviewed and run before it is merged.
5. When an agent mistake gets through, I fix the code and add a test or a rule so it cannot happen again, and log it in `docs/agent-log.md`.

This section is the plan. The evidence is what gets shown: each `agent-log.md` entry links to the commit with the mistake, the test or rule that now catches it, and the fix. By the end of the demo release the log should hold at least a few real entries, and the README points to the best one.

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
- Assign vehicles to Org Users (FR-U3); an Org User reads every vehicle and adds records only for assigned vehicles (3.3).
- Compliance records (FR-V2) and manual odometer readings with the meter model (FR-V3, FR-V3a: lower readings rejected).
- Drivers, basic (FR-V4).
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

## 14. Decisions made

1. Product name: FleetCheck.
2. The roadmap includes New Zealand and one Australian state (New South Wales); the demo release has NSW registration and safety check only.
3. Front end: static Vue build served by Nginx in Azure Container Apps, which also proxies `/api` to an internal-only back end.
4. Org Admins edit vehicle facts; Org Users only add records to their assigned vehicles.
5. Announcements: managed by the Super Admin; latest three on every dashboard, full text in a dialog.
6. Org Admins add their own users and assign vehicles; Org Users maintain odometer, maintenance, costs and usage for assigned vehicles.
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
