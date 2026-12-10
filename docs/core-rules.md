# Core rules (full text)

The hard rules as `CLAUDE.md` held them until 2026-12-10, word for word. `CLAUDE.md` keeps one line for each; read the section here before code in that area: data access (Tenant isolation), endpoints (Permissions), rules (Compliance engine), dates, vehicle status, telematics, migrations, errors and logging. The coding standards themselves are `docs/backend.md`, `docs/frontend.md`, `docs/database.md` and `docs/design-system.md`, unchanged.

## Layers
- Domain references nothing. Application references Domain. Infrastructure references Application and Domain. Api references Application (and Infrastructure only in `Program.cs` for registration).
- Controllers are thin: validate, call one use case, return. No `DbContext` in controllers.
- Business rules live in Domain, not in controllers, EF configurations or the front end.
- These rules are enforced by `Architecture.Tests`. Do not weaken or skip an architecture test to make a build pass; fix the code.

## Tenant isolation (SPEC 7.1)
- The current tenant comes from `ICurrentTenant`, which reads the token (or, for webhooks, the API key). Never accept `tenantId` from a request body, query string or route. DTOs must not have a `TenantId` property.
- The one exception (SPEC 7.1 rule 1): every Super Admin endpoint under `/api/platform/organisations/{organisationId}/...`, and only those, each with a platform-only permission. Creating an organisation (SPEC FR-T5) creates it, then its first Org Admin and subscription inside `TenantScope.For` the new organisation, in the same transaction. The organisation is loaded first (404 if missing), the work runs inside `TenantScope.For` it, and every record ID is loaded inside that scope (another organisation's record is 404). Each has tests: an organisation user's token gets 403, and a record of organisation X addressed under Y gets 404 and stays unchanged.
- Every tenant-owned entity implements `ITenantOwned` and gets the global query filter. `TenantId` is set in `SaveChanges` from `ICurrentTenant`, never from input.
- `IgnoreQueryFilters()` may only be called inside `PlatformQuery` (Super Admin features, including the start-up check that no organisation user has FleetAdmin's email, SPEC FR-A4) and `SignInLookup` (sign-in: by email, returning only ID, organisation, password hash and status; by refresh-token hash, returning only token ID, user, organisation, family, expiry and revoked state). Anything done with what it finds runs inside `TenantScope.For` that organisation. Anywhere else fails the architecture test.
- When a request refers to another record by ID (vehicle, driver, device, user, class), load it through the filtered context and return 404 if it is not found. Never link by a raw ID without loading it.
- Background jobs, imports and the telematics processor must run inside `TenantScope.For(tenantId)`. Code that reads tenant data with no tenant context must throw, not return everything.
- A record from another tenant returns 404, never 403.
- Every new endpoint that reads or writes tenant data needs a cross-tenant test in `Integration.Tests/TenantIsolation`.
- A cross-tenant test forges the strongest request it can: the current tenant's own ID, the other tenant's record ID and that record's real row version, not only the obvious attack.

## Permissions
- Every endpoint has `[Authorize(Policy = "<permission>")]` or an explicit `[AllowAnonymous]` with a comment saying why. Hiding a button in the UI is not a permission check.
- The one exception: an endpoint that needs only a signed-in user, about their own account (`/api/auth/me`, and later logout and changing one's own password), has plain `[Authorize]` and is listed by name, with its reason, on the signed-in-only allow-list in `Architecture.Tests/EndpointTests`. The test fails any other endpoint with plain `[Authorize]`, and any list entry that is not such an endpoint.

## Compliance engine
- Rules are pure functions of (vehicle facts, records, rule version parameters, evaluation date). No `DateTime.Now`, `DateTimeOffset.UtcNow`, clock, database, HTTP or logging calls inside rules.
- Every rule cites its source (URL and date checked) in a comment and in its tests.
- Rule relationships are declared (`replaces`, cumulative, exclusive group), never inferred from the jurisdiction level. Only exclusive conflicts and multiple class matches raise Needs review (SPEC FR-C6).
- A due item can have date, distance and hours limits. Keep them separate; never compare a date with kilometres.
- A date stored on a compliance record (printed expiry) is never changed by recalculation (FR-C4a).
- Do not invent regulation. If a rule detail is not in SPEC section 9 or a cited source, stop and ask.

## Dates and times
- Calendar dates (expiry, first registration, effective dates): `DateOnly` in C#, `date` in PostgreSQL.
- Events (readings, sign-ins, audit): `DateTimeOffset` in UTC, `timestamptz` in PostgreSQL.
- "Today" is calculated once, from the organisation's time zone, through `IBusinessDate`, and passed in. Do not call the system clock anywhere else.

## Vehicle status
- Three fields: operational status (stored), compliance status and review status (calculated). Do not merge them into one enum.
- Moving a vehicle to `in_service` must fail while it is under review or a critical obligation is overdue. Enforce this in Domain, not only in the UI.

## Telematics
- Webhook: verify HMAC over body and timestamp; reject if older than the window; ignore event IDs already seen (unique index). Organisation comes from the API key; the device must belong to it.
- A late event never overwrites a newer live state. A lower odometer is rejected and logged. Points with implied speed above the limit are marked as anomalies and not used for distance.
- The simulator must send data through the real webhook with real signing. Never write simulated data straight into the database.
- SignalR groups are assigned by the server from the token. Clients never send a group name.

## Data and migrations
- Follow `docs/database.md` (names, keys, types, foreign keys, migrations, seed data).
- `snake_case` tables and columns, UUID keys, audit columns, row version on tenant-owned tables.
- One migration per change, with a clear name. Never edit a migration that has been merged; add a new one.
- Use `jsonb` only where SPEC says so (extra attributes, rule parameters, settings).
- When a rule relies on a value stored on new rows, check and test the rows written before the change and the rows the old version writes during the deploy.

## Errors and logging
- Return RFC 7807 problem details. Validation errors list the fields.
- Use Serilog structured logging with the correlation ID. Never log tokens, passwords, API keys or full request bodies from webhooks.
