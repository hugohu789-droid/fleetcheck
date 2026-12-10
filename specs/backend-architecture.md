# Back-end architecture, tenant isolation and API conventions

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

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

> **Demo v1 (Hugo, 2026-12-10):** each resource's contract now lives in its own spec file (index: `SPEC.md`). The conventions below still hold for every endpoint. For the Demo v1 features, the "Demo v1" part of their spec file wins where it differs from the older contract text.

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
