# Back-end coding standards

How back-end code is written. `CLAUDE.md` says what must never happen (tenant isolation, layers, dates); this file says how ordinary code looks. Rules marked **Checked** fail the build or a test when broken; the others are checked in review.

## Endpoints

- **Authorization by default.** A fallback policy requires an authenticated user on every endpoint. An endpoint that must be open has `[AllowAnonymous]` with a comment saying why. Every other endpoint has `[Authorize(Policy = Permissions.<Code>)]`: one policy per permission code in `Application/Authorization/Permissions.cs` (SPEC 3.2), met by a signed-in user whose token carries a `permission` claim with that code. A policy name that is not a code fails `Architecture.Tests/PermissionPolicyNameTests`. **Checked**: `Integration.Tests/Architecture/AuthorizationTests` (the fallback policy is set) and `Architecture.Tests/EndpointTests` (every action has one of the two attributes).
- **Exception: signed-in only.** An endpoint that any signed-in user calls about their own account, where no permission code fits, has plain `[Authorize]` (a valid access token) and an entry with its reason on the signed-in-only allow-list in `Architecture.Tests/EndpointTests`. Today that is `GET /api/auth/me`, `POST /api/auth/logout` and `POST /api/auth/change-password` (the list in `EndpointTests` holds each reason). Anything that reads or changes other records needs a permission. **Checked**: an action with plain `[Authorize]` that is not on the list fails, and so does a list entry that is not such an action.
- **Controllers, not minimal APIs.** The API already uses controllers. They keep each resource's routes, attributes and `[ProducesResponseType]` (which feeds the OpenAPI contract and the generated front-end types) in one class, and the architecture tests can find every endpoint by scanning controller actions. One style only.
- **Routes** are `/api/<plural-resource>`, e.g. `/api/vehicles`, `/api/vehicles/{id}`.
- **Status codes:**

  | Case | Response |
  |---|---|
  | Create | 201 with a `Location` header |
  | Delete | 204 |
  | Record not found, or another organisation's record | 404 (never 403; SPEC 7.1 rule 7) |
  | Concurrency conflict (row version, `xmin`) | 409 with type `urn:fleetcheck:problem:row-changed` |
  | Allowed account, but a business rule refuses the action (a demo account deleting a user) | 403 |
  | Too many sign-in attempts | 429 with problem details and `Retry-After` |
  | Validation error | 400 with problem details listing the fields (error keys below) |

- **Validation error keys** (SPEC 7): the `errors` object is keyed by each field's path as the API description publishes it, in camelCase: `displayName`, `page`, a nested field `address.city`, an array item `items[0].name`. The key is the same whether the validator or the JSON reader refused the field, and never starts with `$.`. One place in Api sets the keys for every endpoint; no validator or controller names a key itself.
- **No NUL in request strings** (SPEC 7): one guard where requests are read refuses any string containing NUL with 400, passwords included: a `JsonConverter<string>` in MVC's JSON options for bodies, and a global action filter for the query string and route values, after the rate-limit filters (so a refused sign-in still counts) and before `ValidationFilter`. Its error keys come from the one place that sets them (above). Checks on single fields (such as `UserFields.IsPlainText`) stay as defence in depth. A way in the guard does not see (form fields and files, headers bound to parameters, a body deserialised outside MVC such as the telematics webhook's, SignalR hub arguments, request properties of type `object`, `char`, `JsonElement`, `JsonNode` or a dictionary) is covered by the task that adds it. The guard's task in `docs/iterations.md` adds the test that sends NUL to every string the API description lists, and an architecture test for those types.
- **Lists are paged.** Every list endpoint takes `page` and `pageSize` (at most 100) and returns `{ items, total, page, pageSize }`.
- **Thin controllers**: validate, call one handler, return (`CLAUDE.md`).

## Application layer

- **DTOs are records.** Endpoints never return entities. **Checked**: `Architecture.Tests/EndpointTests` (no Domain type in an action's return type or in a DTO it returns).
- **Validation with FluentValidation** (SPEC 7, approved with the I1 packages). Each request DTO has an `AbstractValidator<T>` next to it in Application (e.g. `Auth/LoginRequestValidator`); `AddApplication()` registers every validator in the assembly. `Api/ValidationFilter` runs the validator for each action argument and returns 400 with problem details listing the fields. No DataAnnotations on DTOs, and non-nullable reference properties are not implicitly required (`SuppressImplicitRequiredAttributeForNonNullableReferenceTypes`), so a request's rules live in one place. Validators check the request's shape (required, lengths, formats); business rules stay in Domain. **Checked**: `Architecture.Tests/ValidationTests` (every Application type taken by a controller action has a validator).
- **Map by hand**, in the handler or a small static method next to the DTO. No AutoMapper.
- **One handler class per use case** (e.g. `GetHealth`, `UpdateUser`), called directly from the controller. No MediatR.
- **Why not AutoMapper and MediatR** (checked 2026-12-03): since 2025 both are commercial products of Lucky Penny Software, AutoMapper from version 15 and MediatR from version 13. They are free only under a Community licence (organisations under USD 5 million annual revenue) or under the copyleft Reciprocal Public License 1.5. The older free versions get no updates. Hand mapping and plain handler classes need no licence, keep every call visible in the code, and are little extra work at this size. Sources: [launch post](https://www.jimmybogard.com/automapper-and-mediatr-commercial-editions-launch-today/), [licensing update](https://www.jimmybogard.com/automapper-and-mediatr-licensing-update/).
- **Configuration through options**: a class bound to a configuration section with `ValidateOnStart()`, so a missing or wrong setting stops the app at start-up instead of failing on first use. Handlers never take `IConfiguration`.

## Async and data access

- **Async all the way.** Pass the `CancellationToken` down to every EF Core call. Never `.Result`, `.Wait()`, `.GetAwaiter().GetResult()` or `async void`. **Checked**: banned APIs (below).
- **Reads**: `AsNoTracking()` and a `Select` projection straight to the DTO. No lazy loading (no proxies, no navigation loaded on access).
- **Raw SQL**: read with `FromSql` on a `DbSet`, with interpolated parameters. EF Core turns them into SQL parameters and still applies the tenant query filter. Never build SQL from strings. Change data through the `DbContext`, so the tenant filter, the ownership check and the audit columns apply.
  - `ExecuteSql`, `ExecuteSqlInterpolated`, `ExecuteSqlRaw`, `SqlQuery`, `SqlQueryRaw` (and their async forms) skip the tenant filter and `TenantOwnershipInterceptor`, so they could read or change another organisation's rows. `FromSqlRaw` builds SQL from a string. All are banned (**Checked**: `BannedSymbols.txt`, RS0030).
  - `ExecuteUpdate` and `ExecuteDelete` (and their async forms) keep the tenant filter but skip `TenantOwnershipInterceptor` and the audit columns; business data is archived, not deleted (`docs/database.md`). `GetDbConnection()` hands out the connection, and SQL run on it skips everything. Both are banned the same way.
  - They are allowed only in migrations (`FleetCheck.Infrastructure.Persistence.Migrations`) and in types on the allow-list in `Architecture.Tests/RawSqlTests`, which is empty today. An allowed use needs both: RS0030 suppressed on the line with a comment saying why, and the type added to the allow-list with its reason, so the exception is visible in review. **Checked**: `RawSqlTests` reads the compiled code, so a `#pragma` alone does not pass it.
- Database rules (names, types, keys, migrations): `docs/database.md`.

## Domain

- **Entities have private setters** and change state through methods that keep their rules (e.g. `vehicle.SetOperationalStatus(...)`). **Checked**: `Architecture.Tests/DomainEntityTests` (no public or `init` setter on a Domain entity).
- **Business errors are typed exceptions** from Domain or Application (e.g. a rule broken, a record not found, a conflict). One exception handler (`Api/ProblemExceptionHandler`) maps each type to problem details with the status code above: `NotFoundException` is 404. No `catch (Exception)` that swallows an error; catch only what you can handle, and log what you catch. (The health check catches every database error on purpose, logs it and reports `down`, and says so in a comment. The two start-up steps of SPEC FR-A4, creating FleetAdmin and disabling the old Super Admin, catch database errors on purpose, log them and let the API start, because each tries again at the next start. These are the only exceptions.)

## Logging

- **Structured templates**: `logger.LogInformation("Vehicle {VehicleId} archived", id)`, never string interpolation or concatenation in a log call. **Checked**: CA2254 is an error.
- **Never log** passwords, tokens, API keys, connection strings, full webhook bodies or personal data (names, emails, phone numbers). Log IDs instead.
- Use `[LoggerMessage]` source-generated methods for messages logged often.

## Time

- Never read the system clock directly. Inject `TimeProvider` for event times; "today" comes from `IBusinessDate` (`CLAUDE.md`). **Checked**: banned APIs.

## Nullability

- Nullable reference types are on, and warnings are errors.
- No null-forgiving operator (`!`) without a comment on the same or the line above saying why the value cannot be null there.

## Banned APIs

`backend/BannedSymbols.txt`, enforced in every back-end project by `Microsoft.CodeAnalysis.BannedApiAnalyzers` (error RS0030). It bans blocking on tasks (`Task.Result`, `Task.Wait`, `WaitAll`, `WaitAny`, `GetAwaiter().GetResult()`), reading the clock (`DateTime.Now`, `UtcNow`, `Today`, `DateTimeOffset.Now`, `UtcNow`), console output (`Console.Write`, `WriteLine`), `Thread.Sleep`, and raw SQL, bulk updates and the raw connection, which skip the tenant filter or the ownership check (see Raw SQL above). Each entry says what to use instead.

To allow a banned call in one place, suppress RS0030 on that line with a comment saying why. Do not remove entries to make code pass.
