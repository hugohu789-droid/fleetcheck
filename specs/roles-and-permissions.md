# Roles and permissions (RBAC)

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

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
