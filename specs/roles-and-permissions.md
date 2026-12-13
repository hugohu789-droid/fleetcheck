# Roles and permissions (RBAC)

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

## 3. Roles and permissions (RBAC)

### 3.1 Roles

| Role | Scope | Summary |
|---|---|---|
| Super Admin | Whole platform | Manages organisations, subscriptions, system defaults (jurisdictions, default vehicle classes, rule packs, data dictionary, system settings) and platform users |
| Organisation Admin | One organisation | Adds and manages the organisation's users; manages vehicles and drivers, links drivers to users and assigns vehicles to drivers; manages telematics devices, its own vehicle classes (copied from defaults and adjusted) and reminder settings; sees all of the organisation's data and logs |
| Organisation User | One organisation | Works with the vehicles assigned to the driver linked to them (3.4): updates odometer readings, adds inspection, maintenance, cost and usage records, handles to-do items; cannot edit vehicle facts; read-only for everything else in the organisation |

### 3.2 Model

- Permissions are fine-grained codes, e.g. `vehicle:read`, `vehicle:write`, `tenant:manage`, `class:customise`, `report:generate`.
- Roles are sets of permissions. The three roles above are seeded as system roles; the model allows more roles later without code changes.
- Organisation users are stored in `app_user` (tenant-owned), with their roles in `user_role`. Super Admins and other platform users are stored in `platform_user`, with their roles in `platform_user_role`. Each role has a scope, platform or organisation, and can only be given to a user of the same kind, so nobody in an organisation can be made Super Admin (FR-U2). Email is unique across both tables, because login is by email alone (FR-A1).
- Menus are stored in the database and linked to a permission. After login, the back end returns the user's permissions and the menu tree they are allowed to see.
- The front end builds the sidebar and adds routes from that menu tree. A `v-permission` directive hides buttons the user cannot use.
- **The back end is the real gate.** Every API endpoint checks the permission with a policy (`[Authorize(Policy = "vehicle:write")]`). Hiding a menu is only for usability.
- Organisation users can only reach data in their own organisation (tenant isolation, see section 7.1).
- In the demo release, the three roles, their permissions and the menu per role are seeded and fixed. The role editor comes with organisation roles (3.4, task 4, moved forward from Release 3 by Hugo on 2026-12-12); database-driven menus stay in Release 3, since menus in code tied to permissions give the same control. The permission checks on the back end are the same throughout.

### 3.3 Menu per role (Releases 1 to 3)

| Menu | Super Admin | Org Admin | Org User |
|---|---|---|---|
| Dashboard | Platform dashboard | Organisation dashboard | My dashboard |
| To-do | Platform to-dos (e.g. subscriptions ending) | All organisation to-dos | My to-dos |
| Organisations and subscriptions | Yes | No | No |
| Vehicles | No | All, edit vehicle facts and records, assign drivers | Assigned (through their linked driver): add records only; others: read |
| Drivers | No | Read/write, link to users | No (names on vehicles only, FR-V4) |
| Maintenance, costs, usage | No | All vehicles, read/write | Assigned vehicles (through their linked driver): add and edit own entries |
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

### 3.4 Organisation roles, templates and data scope (tasks 4 and 5; Hugo, 2026-12-12)

Built in the iteration after Demo v1 (`docs/iterations.md`). Where this differs from 3.1 to 3.3, this section wins. Patterns borrowed, not code: Samsara, Geotab and Fleetio (built-in roles plus custom roles made of per-module view and edit, and a separate limit on which vehicles); RuoYi's role to menu and button permission tree, and its multi-tenant "tenant package" (templates that bound what a tenant can grant).

**Permissions by menu and function.**
- The permission catalogue stays in code. Each permission belongs to a menu (Vehicles, Drivers, To-dos, Users and roles, ...) and is one function on it: view, create, edit, disable or delete, export. Codes keep their present form (`vehicle:read`, `vehicle:write`); new functions get new codes when a screen needs them.
- `vehicle:assign` (organisation scope, Vehicles menu): create and end vehicle assignments, from the vehicle page or the driver page (FR-V4). Separate from `vehicle:write`. Task 4 adds it to the catalogue and the templates, so every organisation's copies have it; its screens come in task 5.
- Linking a driver to a user, or unlinking them, needs `user:write` as well as `driver:write`: the link decides which vehicles the user can reach.
- `GET /api/permissions` (signed in) returns the catalogue as a tree, menu then functions, each with its code, name and scope (platform or organisation). The role editor shows it as a tree of checkboxes.
- Menus stay in code (`menu.ts`), each entry shown by its view permission; buttons are hidden by the `v-permission` directive. The back end checks every endpoint, as before.

**Role templates and organisation roles.**
- **Platform roles** (`super_admin`) stay as they are: platform-scope, for platform users only (FR-U2).
- **Role templates** (Super Admin, `role_template:manage`): organisation-scope roles kept by the platform. Seeded templates:
  - **Organisation Admin** (`org_admin`): every organisation permission, users and roles, `vehicle:assign` and drivers read and write included.
  - **Fleet Manager** (`fleet_manager`): vehicles, records, readings, `vehicle:assign`, drivers read and write, to-dos, maintenance, costs, usage, classes read; no users or roles, so no linking of drivers to users; no settings.
  - **Compliance Auditor** (`compliance_auditor`): every organisation view permission (drivers read included), the organisation's logs and reports; nothing that writes or assigns.
  - **Driver** (`driver`): vehicle view, odometer readings and records on assigned vehicles, to-dos; no driver permission and no `vehicle:assign`; vehicle scope `assigned`. Added in task 5, not before, so that no Driver user exists while the scope is not enforced.
  - **Organisation User** (`org_user`): as today but without `driver:read`, kept for existing accounts; vehicle scope `all`. Records go only on the vehicles assigned to the driver linked to the user (3.3): for this role that rule stays beside the scope.
- **Organisation roles** are tenant-owned (`ITenantOwned`, section 7.1). Creating an organisation copies every template into it, with its permissions and a link to the template it came from. A migration does the same for the existing organisations and moves each `user_role` row onto the copy of the role it held. A template changed later affects organisations created afterwards only; an organisation keeps its own copies (as vehicle classes do, FR-J5).
- **The Org Admin edits their own organisation's roles** (`role:read`, `role:write`): rename, change permissions and (from task 5) vehicle scope, add a role (empty or copied from another), disable a role no active user holds (409 otherwise). Only organisation-scope permissions can be chosen; a platform one gets 400.
- **Role codes** (task 4; Hugo, 2026-12-13): an organisation's own roles never use a template's code. The system generates the code of a role the Org Admin creates, in a form no template uses, now or later (the Driver template comes after task 4); the Org Admin edits only its name. The code is never taken from the request, and a request that tries to set a template's code gets 400. Only a copy of a template has that template's code.
- **The Organisation Admin role is protected** in every organisation: it cannot be disabled, and its users and roles permissions cannot be removed (400), so an organisation can always manage itself. "At least one active Org Admin" (FR-U1) means at least one active user holding this role.
- **A user's roles** are organisation roles of the user's own organisation, loaded through the tenant filter; another organisation's role ID is 400 on `roles`, the same as one that does not exist.
- **When changes take effect:** the access token carries the user's permission codes, so a role change reaches a signed-in user at their next refresh, within 15 minutes (FR-A2). Disabling a user still revokes their refresh tokens at once (FR-U1).
- **Audit:** organisation roles and their permissions are audited like other business data; templates go to the platform audit log.

**Vehicle scope (task 5).**
- **The scope field, its enforcement and the Driver role arrive together, in task 5** (Hugo, 2026-12-13). Until then every role reaches all vehicles, and the role editor does not show or accept a scope: a role set to `assigned` before it is enforced would still show every vehicle. The roles that exist when the field is added get `all`.
- **The Driver role in existing organisations:** the task 5 migration adds the Driver template and copies it, with its permissions and the link to the template, into every existing organisation. It is safe to run twice: an organisation is skipped only when it already has a role copied from the Driver template, found by its link to the template, never by its code. An organisation's own role that happens to be called driver does not count. It changes data, so Hugo reviews and merges that PR. Organisations created later get the role from the template as usual.
- A role has a vehicle scope, `all` or `assigned`. A user whose roles are all `assigned` sees only the vehicles currently assigned to the driver linked to them (FR-V4): the Vehicles list and page, their records and readings, their due items, the dashboard and the to-dos. Another vehicle is 404, as for another organisation's. Any role with `all` gives all vehicles.
- A user with only `assigned` roles and no linked driver sees no vehicles: an empty list, not an error.
- Everywhere in the specs, a user's "assigned vehicles", "assigned to me" and `assignedToMe` (for vehicles) mean this: the vehicles currently assigned to the driver linked to that user. A to-do's assignee stays a user (FR-R2).
- Vehicle assignments (FR-V4): a vehicle has any number of current drivers, each with a start and end date; the history is kept. A holder of `vehicle:assign` assigns from the vehicle page or the driver page.
- This replaces the stand-in of the Demo v1 to-dos and dashboard, where `vehicle:write` told the whole organisation from an Org User (specs/todos.md, specs/dashboard.md).

### 3.5 Editable roles (task 4; `role:read`, `role:write`, `role_template:manage`)

The API, acceptance criteria and plan for 3.4 without vehicle scope and the Driver role, which are task 5. Approved by Hugo on 2026-12-13.

**Permissions and templates**
- New codes: `vehicle:assign` (Vehicles), `role:read` and `role:write` (Users and roles), `role_template:manage` (platform, Super Admin).
- **Fleet Manager** also gets what Organisation User has for reading: dashboard, compliance rules, announcements and reports. **Compliance Auditor** gets every organisation permission that ends in `:read`, and `report:generate`.
- A function needs its menu's view permission: `vehicle:write`, `vehicle_record:write` and `vehicle:assign` need `vehicle:read`, `driver:write` needs `driver:read`, and so on. The editor ticks and unticks them together; the API answers 400 on `permissions` otherwise.
- **Only the Organisation Admin role holds `user:write` and `role:write`**. In any other role or template they are 400. Whoever holds one can make themselves or anyone else an Org Admin (give a role, reset an Org Admin's password, or add permissions to their own role), so a "smaller" role with either would be an Org Admin in all but name.
- **Dashboard and to-dos cover the whole organisation for every role**, as "every role reaches all vehicles until task 5" says. Today they tell an Org User by the missing `vehicle:write` (`CallerScope`), which would give a Compliance Auditor an empty dashboard. An Organisation User then sees, and can close, all the organisation's to-dos instead of none.
- **Records and readings** keep needing `vehicle:write` as well as `vehicle_record:write` until task 5, since there are no assignments to limit them by. The editor says so beside that permission.

**API**

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `GET /api/permissions` | Signed in | | Menus, each with its functions: `code`, `name`, `scope` (`platform`, `organisation`), `requires` (the view permission, or null), `adminOnly` (only the Organisation Admin role may hold it) |
| `GET /api/roles` | `role:read` | | Every role of the organisation, not paged |
| `GET /api/roles/{id}` | `role:read` | | Role |
| `POST /api/roles` | `role:write` | `name`, `permissions` | 201: Role |
| `PUT /api/roles/{id}` | `role:write` | `name`, `permissions`, `rowVersion` | Role |
| `POST /api/roles/{id}/disable`, `/enable` | `role:write` | `rowVersion` | Role |
| `GET /api/platform/role-templates`, `/{id}` | `role_template:manage` | | Templates, or one |
| `PUT /api/platform/role-templates/{id}` | `role_template:manage` | `name`, `permissions`, `rowVersion` | Template |

- **Role:** `id`, `code`, `name`, `templateCode` (null for the organisation's own roles), `status` (`active`, `disabled`), `isProtected` (the Organisation Admin role), `isLocked` (a template's copy in a shared test organisation, below), `activeUserCount`, `permissions` (codes, sorted), `rowVersion`. **Template:** `id`, `code`, `name`, `isProtected`, `permissions`, `rowVersion`.
- `name` is 1 to 50 characters and unique in the organisation without case (400 on `name`). `permissions` holds at least one organisation permission; an unknown or platform code is 400 on `permissions`.
- **Codes:** a role the Org Admin creates gets `custom_` and a unique ID. Template codes never start with `custom_`, which a test checks. Any `code` in a request body is 400 on `code`.
- **Copying a role** is done in the editor: it opens a new role filled from the other one. The copy is the organisation's own role, so it has no template link. A copy of Organisation Admin leaves out `user:write` and `role:write`.
- **Disabling** a role an active user holds is 409 with its own problem type. The check, and giving a role to a user or enabling a user, take the organisation's row lock, so a role cannot be disabled while it is being given. A disabled role cannot be given and grants nothing to a disabled user who still holds it, once that user is enabled again.
- **Users:** `roles` in the requests of `/api/users` becomes a list of role IDs, and in its responses `[{ id, code, name }]`. The `role` filter takes a role ID. `GET /api/auth/me` returns `[{ code, name }]`, so the profile and the user menu show an organisation's own names. Adding an Org Admin (task 3) gives the organisation's copy of `org_admin`.
- **In the two shared test organisations, the copies of the templates cannot be renamed, changed or disabled** (403). The shared Org Admin's password is public, so one visitor could otherwise take a permission away from everyone who comes after. The rule goes by organisation, not by who asks, since a visitor can also add an Org Admin of their own. Visitors can still create and edit the organisation's own roles.
- Templates can be renamed and their permissions changed, not added or removed. The Organisation Admin template has the same protection as its copies.

**Screens**
- A new sidebar entry **Roles** (`/roles`) under Administration, for `role:read` and `role_template:manage`. An Org Admin sees the organisation's roles, the Super Admin sees the templates with a note that changes reach only organisations created later. "Users and roles" becomes "Users".
- A list, and an editor page with the name and a tree of checkboxes per menu. Without `role:write` the editor is read-only. The protected permissions are ticked and locked, with the reason.
- After a save: "People who are signed in get the change within 15 minutes."
- The user form and the role filter list the organisation's active roles.

**Database** (one migration; it updates and deletes rows, so Hugo merges)
- New tenant-owned tables `organisation_role` (code, name, template link, status) and `organisation_role_permission`. `role` keeps the platform role and the templates.
- `user_role` gets a nullable `organisation_role_id`, with a composite foreign key so that it cannot point at another organisation's role. `role_id` becomes nullable and is still written for copies of templates, so the old version keeps working while the new one deploys. A later migration drops it.
- The migration adds the permissions and the two templates, removes `driver:read` from `org_user`, copies every template into every organisation, and fills `organisation_role_id` from `role_id`.
- **During the few minutes of the deploy**, a user or organisation created by the old version gets no organisation role, so that user has no permissions. The release PR's checklist has a query that finds them, and the same copy statements, which are safe to run again, repair them.

**Acceptance criteria**
1. After the migration every organisation has its own copy of the four templates, and every existing user has the permissions they had before, except that an Organisation User no longer has `driver:read`.
2. A new organisation gets copies of the templates as they are at that moment. Changing a template later changes no organisation's role.
3. An Org Admin creates a role, gives it to a user, and that user, after signing in, sees only the menus and buttons of that role; every other endpoint answers them 403.
4. A changed role reaches a signed-in user at their next refresh.
5. A Fleet Manager can edit vehicles and cannot open Users or Roles. A Compliance Auditor sees the whole dashboard and gets 403 on every write.
6. A platform permission, `user:write` or `role:write` in another role, a function without its view permission, a `code` in the request, or a name already used is 400 with the field named.
7. The Organisation Admin role cannot be disabled or lose its users and roles permissions (400). Disabling a role an active user holds is 409, also when it is given to a user at the same moment.
8. Another organisation's role is 404 on every role endpoint, and 400 on `roles` when given to a user, the same as a role that does not exist.
9. In a shared test organisation, changing a template's copy is 403 for any of its users; creating and editing an own role works.
10. Role changes are in the organisation's audit log, template changes in the platform's.
11. The list and the editor work at 360 px.

**Plan**
- **Back end:** the catalogue with menus; the two entities and the migration; sign-in permissions read from the organisation's roles; role and template endpoints; users on role IDs; creating an organisation and the demo seeder copy the templates.
- **Front end:** a `roles` module (list, editor, permission tree) used for both roles and templates; the user form, filter, profile and user menu on names from the API.
- **Tests:** a migration test on a database with existing users, one integration test per criterion, a cross-tenant test per endpoint, the disable and give race, component tests for the tree and the editor, and screenshots at 360 and 1440 px.
- **Size:** one PR as the rules ask, but larger than the usual 800 lines, probably about twice that. No new package.
- It touches permissions and tenant isolation, so the reviewer runs on it. Hugo merges it because of the migration.

### 3.6 Vehicle scope and the Driver role (task 5, part 2)

Approved by Hugo, 2026-12-13. The rules are "Vehicle scope" in 3.4; this part says how they are applied. Drivers and assignments come first, as part 1 (`specs/vehicles.md`).

**What a limited user sees.** A user is limited when none of their active roles has scope `all`.
- The Vehicles list and page, records, readings, due items, dashboard and to-dos cover only the vehicles now assigned to their driver. Any other vehicle or to-do is 404. With no linked driver, or an archived one, every list is empty.
- The scope and the assignments are read from the database on each request, not from the access token. A changed scope or assignment takes effect at once; permissions still change at the next refresh.
- One place in the code answers "which vehicles may this user see", and every vehicle, due item, record, reading and to-do read for a screen goes through it. An architecture test lists the classes allowed to read those tables directly (the engine, the daily job and the demo seeder).

**Roles**
- Roles and templates get `vehicleScope` (`all`, `assigned`) in their requests and responses. It is required when creating or saving one.
- A role of scope `assigned` cannot hold `vehicle:write` or `vehicle:assign` (400 on `permissions`): it could otherwise add vehicles it cannot see, or assign itself any vehicle. The Organisation Admin role is always `all` (400 on `vehicleScope`). A token from before someone's roles were limited still holds `vehicle:write` for up to 15 minutes: adding a vehicle with it is 403.
- **The Driver template** (`driver`, scope `assigned`): `dashboard:read`, `todo:read`, `todo:write`, `vehicle:read`, `vehicle_record:write`. The dashboard is added to what 3.4 lists, so a driver starts on a page about their own vehicles.
- The editor shows the scope as two choices, "All vehicles" and "Only vehicles assigned to the person", and unticks and locks the two permissions above for the second.
- In the shared test organisations the Driver copy is locked like the other copies (3.5).
- `GET /api/permissions` also gives `needsAllVehicles` for each function: true for the two a role of scope `assigned` cannot hold, so the editor keeps no list of its own.
- A role that sees drivers (`driver:read`) but only assigned vehicles sees, of every driver, only the assignments of those vehicles, and counts only those.

**Seeing and closing to-dos.** The scope decides which to-dos and dashboard figures a user sees. Closing a to-do follows the rule for records: with `vehicle:write` any visible one; without it, only those of vehicles assigned to their driver (403 otherwise). So an Organisation User (scope `all`) sees the whole organisation's dashboard and to-dos, and closes only those of their own vehicles. Where `specs/dashboard.md` and `specs/todos.md` still limit an Organisation User's view to their assigned vehicles, this replaces it; part 2 corrects those lines.

**Database** (one migration; it changes data, so Hugo merges)
- `role` and `organisation_role` get `vehicle_scope`, `all` for every existing row.
- It adds the Driver template and copies it into every existing organisation, skipping one that already has a copy by its template link. The statements are safe to run twice.
- **During the deploy** the old version does not know the scope: an organisation it creates then gets a Driver role of scope `all`. The PR has a query that finds such a role and a statement that repairs it (`AddRoleVehicleScope.RepairDriverScope`). It leaves a role an Org Admin has edited since.

**Acceptance criteria**
1. After the migration every organisation has one Driver role of scope `assigned`, also one that already has its own role named "Driver"; running the statements again changes nothing. Every other role has scope `all`, and its users see what they saw before.
2. A Driver user sees only the vehicles assigned to their driver: in the list and its total, the search, the dashboard's counts and lists, and the to-dos. Another vehicle of the organisation is 404 on read, record and reading, and its to-do is 404 on done and dismiss.
3. A Driver user without a linked driver, with an archived one, or whose assignment has ended sees empty lists, from the next request.
4. A user with a Driver role and a role of scope `all` sees every vehicle. If the second role is disabled or taken away, they are limited again.
5. A role of scope `assigned` with `vehicle:write` or `vehicle:assign`, and the Organisation Admin role with scope `assigned`, are 400.
6. An Organisation User sees the whole dashboard and every to-do, and gets 403 on closing one of a vehicle not assigned to them.
7. Two organisations with a Driver each: neither sees the other's vehicles (cross-tenant test).
8. The exit check of `docs/iterations.md` works on the live site.

**Plan for task 5, two PRs**
- **PR 1, drivers and assignments:** two entities and a migration, the endpoints, the Drivers pages, the vehicle page's drivers, records on assigned vehicles, demo drivers. Complete on its own: an Org Admin manages who drives what.
- **PR 2, vehicle scope and the Driver role:** the scope field, its enforcement and the Driver role together, as decided on 2026-12-13, with the role editor's choice.
- **Tests:** one integration test per criterion, a cross-tenant test per endpoint, the races, the migration run twice on a database with existing users, component tests for the forms, screenshots at 360 and 1440 px.
- No new package. Both touch permissions, so the reviewer runs on both.
