# Organisations, subscriptions and payments (organisations: current task 1; subscriptions and payments: frozen)

Part of the product spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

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
- FR-T5 Creating an organisation also creates its first Organisation Admin user, with a temporary password shown once and "must change password" set (FR-A1), and its first subscription with the defaults (user limit 10). Copying the default vehicle classes for its jurisdiction comes with the vehicle classes (I3). It also copies the organisation role templates into the organisation's own roles (3.4), once task 4 adds them; until then the first admin gets the system `org_admin` role.
- **Until subscriptions are built** (Hugo, 2026-12-12; `docs/iterations.md`, Later): creating an organisation makes no subscription. An organisation without one has no user limit (FR-U3) and is never "subscription ended" (FR-T4); `subscriptionEndDate` and `userLimit` in the organisation summary are null. The subscription and payment endpoints and screens are not built; the organisation page shows no subscription section.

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
- **Required fields and lengths** (Hugo, 2026-12-10), beyond those given with the Organisation above: `primaryContact.name` (1 to 200 characters) and `primaryContact.email` and `billingEmail` (each a valid email, at most 254 characters) are required, and `primaryContact.phone` is null or at most 30 characters, as for users. In an address, `line1`, `city`, `postcode` and `country` are required; `line1`, `line2`, `city` and `region` are each at most 100 characters, `line2` and `region` may be null, and `postcode` is at most 10 characters. `country` is `NZ` or `AU`, and the screens fill it in from the jurisdiction. `physicalAddress` is required. `firstAdmin.displayName` is 1 to 200 characters and `firstAdmin.email` is required, a valid email and at most 254 characters, as for users. The text in the organisation's editable fields and in `firstAdmin` is trimmed before its checks: a blank optional field is stored as null, and a blank required field counts as missing. The codes (`jurisdictionCode`, `timeZone`, `currency` and an address's `country`) are not trimmed and must match a choice exactly (Hugo, 2026-12-10). The physical address's `country` must be the jurisdiction's country (`NZ` for `NZ`, `AU` for `AU-NSW`); the postal address may be in either. A missing, too long or invalid field (an email that is not valid, another country) gets 400 on that field, by its path (`physicalAddress.line1`, or `physicalAddress` when the address is missing; Hugo, 2026-12-10).
- **Creating** sets the status to `trial`, and creates the first Org Admin (must change password, FR-A1) and the first subscription with the defaults (FR-T2), in one transaction (FR-T5). The first Org Admin's email follows the email rules of 3.2 and FR-A4; an email already used gets 400 on `firstAdmin.email`.
- **Status:** any status may be set from any other; setting the one it already has is 400 on `status`. Suspending or cancelling revokes the users' refresh tokens (FR-T1). The reason goes to the audit log.
- **Built in task 1** (2026-12-12; where these differ from the text above, these win):
  - The reason is kept on the organisation (`status_reason`), so the audit log records it with the status change; the audit log itself has no reason field.
  - The code is given by a database sequence (`FC-0001`, four digits and more), so two organisations created at once never share one; the two shared test organisations got theirs when the column was added.
  - The temporary password is 16 letters and digits that cannot be misread for one another (no 0/O, 1/l/I), from a cryptographic random source, and appears in the 201 answer only.
  - Sign-in with the right password for a user of a suspended or cancelled organisation is 403 with problem type `urn:fleetcheck:problem:organisation-suspended` and the security log reason `OrganisationInactive`; the sign-in page says "Your organisation's access has been suspended. Contact (product name) support." Refresh is 401 and revokes the user's refresh tokens, as for a disabled account.
  - The organisations written before these fields existed keep them empty in the database; the API answers them as null and every edit sets them. The demo seeder fills in the two shared test organisations' details once, at start, while their legal name is empty (invented details, emails on the test domain), and never changes them after.
  - The list's active user count reads every organisation's users through `PlatformQuery` (SPEC 7.1 rule 2), with its reason logged.
  - The first Org Admin's "must change password" (FR-A1) is enforced in this task: any other endpoint is 403 with problem type `urn:fleetcheck:problem:password-change-required`, `GET /api/auth/me` returns `mustChangePassword`, and the front end keeps the account on the profile page, with the change-password form open, until it is changed. Only organisation users carry the mark so far; platform users get it with the user management task.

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
