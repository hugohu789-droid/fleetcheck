# Users (current: tasks 2, 3 and 5)

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.3 Users (Super Admin, Org Admin)
- FR-U1 Create, edit and disable users; assign roles; reset password. Users are disabled, never deleted.
  - **Creating a user** and **resetting a password** each give a temporary password, shown once, and set "must change password" (FR-A1), except for a shared account (FR-A4), which could never clear the mark.
  - **A reset** and **disabling a user** each revoke all the account's refresh tokens in the same transaction, so no earlier session lives on.
  - **Organisation users:** email, display name, phone (optional), job title (optional), status, roles, shared (FR-A4), must change password, password changed at, last signed in at, disabled at, disabled by.
  - **Platform users:** email, display name, phone (optional), status, roles, must change password, password changed at, last signed in at.
- FR-U2 An Org Admin can only manage users in their own organisation and cannot grant Super Admin.
- FR-U3 Org Admins add Org Users to their own organisation. Vehicles are assigned to drivers, not to users (FR-V4; Hugo, 2026-12-12); a user can be linked to one driver (by a holder of `user:write`, the Org Admin), and then works with the vehicles assigned to that driver. The subscription's user limit (FR-T2) counts active users only; an organisation without a subscription has no limit (4.2, until subscriptions are built). Creating a user locks the organisation's row, so two requests cannot both take the last place. A vehicle can have one or more assigned drivers; assignments have start and end dates, and the history is kept (FR-V4). Disabling a user changes neither their driver nor the assignments.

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

- **User:** `id`, `email`, `displayName`, `phone` (null or at most 30 characters), `jobTitle` (null or at most 100 characters), `status` (`active`, `disabled`), `roles` (`[{ id, code, name }]`, by name), `isShared` (FR-A4), `mustChangePassword`, `lastSignedInAt` (null until the first sign-in), `disabledAt` (null when active), `rowVersion`. The email is set when the user is created and not changed here.
- `roles` in a request holds the IDs of at least one of the organisation's active roles (3.5); any other ID, such as a platform role's or another organisation's, gets 400 on `roles` (FR-U2). A user may keep a disabled role they already hold. The `role` filter takes a role's ID. On `PUT`, `roles` may be left out (null), which keeps the current roles; an empty list gets 400.
- **Choosing roles in the form:** a new user starts with no role ticked, so the admin chooses each one. When the active roles ticked include both one limited to assigned vehicles and one for all vehicles, the form says that the person will see all vehicles (3.4); it can still be saved. Until 2026-12-13 Organisation User was ticked for a new user, and a Driver given it as well saw every vehicle.
- **As built (task 2):** `isShared` is the API name; the column stays `is_demo` (renaming it would be a migration that renames a column). `lastSignedInAt` is read from the security log's latest successful sign-in, not stored on the user, so a sign-in writes no user row (no version change, no lock). No user limit is checked yet: no organisation has a subscription (4.2). "Password changed at" (FR-U1) is not stored yet; it comes with the first screen that shows it. Because `lastSignedInAt` comes from the security log, the log's retention (FR-L6, Later) must keep each user's latest successful sign-in, or move it to the user row, so that an old sign-in does not turn back into "never". The Super Admin's Users menu entry (SPEC 3.3) shows the coming-soon page until platform users are built.
- **A mark set while signed in** (a reset): every request but the profile's then gets 403 `password-change-required` (FR-A1); the front end takes the account to the profile page to choose a password.
- **The user limit** (FR-U3): creating or enabling a user when the active users already reach the limit gets 409 with problem details saying so; both lock the organisation's row.
- **Shared accounts** (FR-A4): changing, disabling, enabling, re-roling or resetting a shared account gets 403; a shared Org Admin's `email` must be on the test domain, or 400 on `email`.
- **An email already used**, in any organisation or by a platform user (3.2), gets 400 on `email`, "already used". This tells a non-shared Org Admin that the email exists somewhere; that is accepted (Hugo, 2026-12-08): they are a customer's administrator, not the public, and the shared Org Admins, whose password is public, can only set emails on the test domain (FR-A4), so the public cannot probe real emails this way. That holds only in this order: for a shared Org Admin the test-domain check runs first, and an email it refuses is never looked up for uniqueness, so an off-domain email gets the test-domain answer whether or not it exists. The build tests it: a shared Org Admin sends an off-domain email used in another organisation (or by a platform user) and one used nowhere, and both get the same test-domain answer.
- **An organisation always keeps at least one active Org Admin.** Disabling its last active Org Admin, or removing the `org_admin` role from them, gets 409 with problem details saying so. The check and the change run under the organisation's row lock, the same lock as the user limit, so two admins disabling each other at once cannot both succeed.
- An Org Admin cannot disable themselves or remove their own `org_admin` role (400). They cannot reset their own password here either (400): it would sign them out, with the temporary password on the page that sign-out leaves; they change it on the profile page. Disabling and resetting oneself get problem type `self-change`.
- The Super Admin's endpoints for an organisation's users are below (task 3). Those for platform users and for changing shared accounts (FR-A4) are not built yet; each is written here first.

#### An organisation's users (Super Admin, task 3; `tenant:manage`; FR-U1, FR-T5; 7.1 rule 1, exception)

On the organisation page, the Super Admin sees the organisation's users, adds an Org Admin, resets a password, and disables or enables a user: for example, when an organisation's only admin has lost their password.

| Method and path | Request | Response |
|---|---|---|
| `GET /api/platform/organisations/{organisationId}/users` | As `GET /api/users` | List of users |
| `GET /api/platform/organisations/{organisationId}/users/{id}` | | User |
| `POST /api/platform/organisations/{organisationId}/users` | `email`, `displayName`, `phone`, `jobTitle` | 201: `{ user, temporaryPassword }` |
| `POST /api/platform/organisations/{organisationId}/users/{id}/disable` | `rowVersion` | User |
| `POST /api/platform/organisations/{organisationId}/users/{id}/enable` | `rowVersion` | User |
| `POST /api/platform/organisations/{organisationId}/users/{id}/reset-password` | `rowVersion` | `{ user, temporaryPassword }` |

- The users, their fields and every rule are those of the Org Admin's endpoints above, except where this section says otherwise. The organisation is loaded first (404 if missing) and the work runs inside its tenant scope; a user of another organisation is 404.
- **Creating** always gives the `org_admin` role; the request has no `roles`. The organisation's other people, names and roles are managed by its own Org Admins, so there is no edit here.
- **The last active Org Admin** cannot be disabled here either (409): add another first.
- **Shared accounts** are listed, marked as shared, and cannot be changed here yet (403). Changing one needs `org_user:manage` (FR-A4), which comes with that task.
- **A suspended or cancelled organisation's** users can be managed, but cannot sign in until it is trial or active again (FR-T1).
- `disabled_by` holds the Super Admin's ID when they disable a user.

**Acceptance criteria**
1. The organisation page lists the organisation's users with name, email, roles, status and last sign-in, and no other organisation's.
2. Adding an Org Admin shows a temporary password once. That person signs in with it, must change it, and can then manage the organisation's users. An email already used gets an error on the field.
3. Resetting a password shows a new temporary password once and ends the user's sessions; the old password no longer works.
4. Disabling a user ends their sessions and stops them signing in; enabling lets them sign in again. Disabling the last active Org Admin is refused with a message that says why.
5. A shared account shows no buttons, and the API refuses every change to it (403).
6. Every endpoint answers 403 to an organisation user's token, and 404 for an organisation that does not exist. A user of organisation X addressed under Y, with their real row version, is 404 and unchanged.

**Plan**
- **API:** a `PlatformOrganisationUsersController` and thin use cases that check the organisation exists, open `TenantScope.For` it, and call the task 2 code (`IUsers`, `IUserUpdates`). No migration, no new permission, no new package.
- **UI:** a Users card on the organisation page with the list, "Add Org Admin" and the row actions. The users module's table, dialogs and form are reused, with the API calls passed in.
- **Tests:** integration tests for each criterion, cross-organisation tests for every endpoint, component tests for the card and the form, and screenshots at 360 and 1440 px.
- The PR touches permissions and tenant isolation, so the reviewer runs on it.
