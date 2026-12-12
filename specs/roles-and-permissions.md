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
