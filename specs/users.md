# Users (current: tasks 2, 3 and 5)

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.3 Users (Super Admin, Org Admin)
- FR-U1 Create, edit and disable users; assign roles; reset password. Users are disabled, never deleted.
  - **Creating a user** and **resetting a password** each give a temporary password, shown once, and set "must change password" (FR-A1), except for a shared account (FR-A4), which could never clear the mark.
  - **A reset** and **disabling a user** each revoke all the account's refresh tokens in the same transaction, so no earlier session lives on.
  - **Organisation users:** email, display name, phone (optional), job title (optional), status, roles, shared (FR-A4), must change password, password changed at, last signed in at, disabled at, disabled by.
  - **Platform users:** email, display name, phone (optional), status, roles, must change password, password changed at, last signed in at.
- FR-U2 An Org Admin can only manage users in their own organisation and cannot grant Super Admin.
- FR-U3 Org Admins add Org Users to their own organisation. Vehicles are assigned to drivers, not to users (FR-V4; Hugo, 2026-12-12); a user can be linked to one driver, and then works with the vehicles assigned to that driver. The subscription's user limit (FR-T2) counts active users only; an organisation without a subscription has no limit (4.2, until subscriptions are built). Creating a user locks the organisation's row, so two requests cannot both take the last place. A vehicle can have one or more assigned drivers; assignments have start and end dates, and the history is kept (FR-V4). Disabling a user changes neither their driver nor the assignments.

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

- **User:** `id`, `email`, `displayName`, `phone` (null or at most 30 characters), `jobTitle` (null or at most 100 characters), `status` (`active`, `disabled`), `roles` (codes: `org_admin`, `org_user`), `isShared` (FR-A4), `mustChangePassword`, `lastSignedInAt` (null until the first sign-in), `disabledAt` (null when active), `rowVersion`. The email is set when the user is created and not changed here.
- `roles` holds at least one organisation role; a platform role gets 400 on `roles` (FR-U2). On `PUT`, `roles` may be left out (null), which keeps the current roles; an empty list gets 400.
- **As built (task 2):** `isShared` is the API name; the column stays `is_demo` (renaming it would be a migration that renames a column). `lastSignedInAt` is read from the security log's latest successful sign-in, not stored on the user, so a sign-in writes no user row (no version change, no lock). No user limit is checked yet: no organisation has a subscription (4.2). "Password changed at" (FR-U1) is not stored yet; it comes with the first screen that shows it. Because `lastSignedInAt` comes from the security log, the log's retention (FR-L6, Later) must keep each user's latest successful sign-in, or move it to the user row, so that an old sign-in does not turn back into "never". The Super Admin's Users menu entry (SPEC 3.3) shows the coming-soon page until platform users are built.
- **A mark set while signed in** (a reset): every request but the profile's then gets 403 `password-change-required` (FR-A1); the front end takes the account to the profile page to choose a password.
- **The user limit** (FR-U3): creating or enabling a user when the active users already reach the limit gets 409 with problem details saying so; both lock the organisation's row.
- **Shared accounts** (FR-A4): changing, disabling, enabling, re-roling or resetting a shared account gets 403; a shared Org Admin's `email` must be on the test domain, or 400 on `email`.
- **An email already used**, in any organisation or by a platform user (3.2), gets 400 on `email`, "already used". This tells a non-shared Org Admin that the email exists somewhere; that is accepted (Hugo, 2026-12-08): they are a customer's administrator, not the public, and the shared Org Admins, whose password is public, can only set emails on the test domain (FR-A4), so the public cannot probe real emails this way. That holds only in this order: for a shared Org Admin the test-domain check runs first, and an email it refuses is never looked up for uniqueness, so an off-domain email gets the test-domain answer whether or not it exists. The build tests it: a shared Org Admin sends an off-domain email used in another organisation (or by a platform user) and one used nowhere, and both get the same test-domain answer.
- **An organisation always keeps at least one active Org Admin.** Disabling its last active Org Admin, or removing the `org_admin` role from them, gets 409 with problem details saying so. The check and the change run under the organisation's row lock, the same lock as the user limit, so two admins disabling each other at once cannot both succeed.
- An Org Admin cannot disable themselves or remove their own `org_admin` role (400). They cannot reset their own password here either (400): it would sign them out, with the temporary password on the page that sign-out leaves; they change it on the profile page. Disabling and resetting oneself get problem type `self-change`.
- The Super Admin's endpoints for platform users and for shared accounts of any organisation come with the user management task, written here first.
