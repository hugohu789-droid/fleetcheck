# Iterations

Full plan: `SPEC.md` section 13. Mark tasks done only when they meet the definition of done in `CLAUDE.md`.

## Current: I1 Sign-in, roles and tenant isolation

Exit check: each role signs in on the live site and sees its own menu; the isolation tests pass in CI.

One line is one pull request. The agent merges a PR once CI is green and the reviewer reports no must-fix. "Hugo merges" marks a PR that Hugo still merges (`CLAUDE.md`, Merging), so the agent stops there.

Done
- [x] Back-end coding standards: `docs/backend.md` (endpoints, routes and status codes, paged lists, DTOs mapped by hand, one handler per use case, async and data access, typed business exceptions, logging, options, nullability), linked from `CLAUDE.md`; fallback authorization policy; `BannedApiAnalyzers` with `BannedSymbols.txt`, CA2254 as an error; architecture tests for the fallback policy, no entities in responses and no public setters on Domain entities. Hugo merges (`CLAUDE.md`, new package, authorization)
- [x] Database conventions and the migration pipeline: `snake_case` names, UUID keys, audit columns, row version; first migration (`tenant`); migration bundle run against Neon in `main.yml` before deploy. Hugo merges (migration)
- [x] Tenant isolation core, SPEC 7.1 rules 1, 2 and 7: `ICurrentTenant` from the token, `ITenantOwned` with the global query filter, `TenantId` set on save, a tenant-owned query with no tenant throws, `PlatformQuery`, other tenant's record is 404; architecture test that no DTO has `TenantId`. Hugo merges (tenant isolation)
- [x] Users, roles and permissions: tables (`app_user`, `role`, `permission`, `role_permission`, `user_role`, and `platform_user` and `platform_user_role` for the Super Admin, who belongs to no organisation), the three system roles and the full permission catalogue from SPEC 3.3 seeded by migration; one authorization policy per permission code. No `menu` table in the demo release: the menu is defined in front-end code (SPEC 3.2; database-driven menus come in Release 3). Hugo merges (permissions, migration)
- [x] Login and access token (FR-A1, FR-A2): `POST /api/auth/login` with ASP.NET Core Identity's password hasher, 15-minute JWT, `GET /api/auth/me` returning the user and their permissions. Needs the `JWT_SIGNING_KEY` GitHub secret (passed to Container Apps as a secret); the agent tells Hugo before this PR is merged. Hugo merges (secrets and infrastructure)
- [x] Refresh token and logout (FR-A2, FR-A3): `refresh_token` (organisation users, tenant-owned) and `platform_refresh_token` (Super Admin) tables storing only a hash of each token, found by hash through `SignInLookup` (SPEC 7.1 rule 2); 7-day token in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie with path `/api/auth`; rotation on `POST /api/auth/refresh`; reuse detection: a revoked token presented again revokes the user's whole token family; `POST /api/auth/logout` revokes the token. Refresh is refused for a disabled account, and that attempt revokes all the account's refresh tokens (reviewer note on #26: a disabled user otherwise keeps policy-protected access until the 15-minute access token expires). Revoking on disable comes with the disable operation (FR-U1, noted below).
- [x] Absolute session lifetime (FR-A2): each token family records when its first sign-in happened; a refresh more than 30 days after that returns 401 and does not rotate. Applies to organisation users and the Super Admin.
- [x] Refresh token cleanup (FR-A2): a daily hosted job deletes refresh token rows 30 days after they expire or are revoked, for each organisation inside `TenantScope.For` that organisation, then the platform rows with no scope; tested so that a run for one organisation leaves the others' rows alone (SPEC 7.1 rule 4).
- [x] Front-end coding standards: `docs/frontend.md` (list pages, page states, forms, data fetching, dates, statuses, accessibility, tests), linked from `CLAUDE.md`; ESLint rules for what a tool can check (`no-explicit-any`, `vue/no-v-html`, axios only in `shared/api`, no imports of another module's internals, no `localStorage` or `sessionStorage`, `eslint-plugin-vuejs-accessibility`). Hugo merges (`CLAUDE.md`, new package)

In review
- [ ] Forwarded headers: the API takes the client IP and scheme from `X-Forwarded-*` only when the request comes from our own proxy (Nginx and the Container Apps ingress); a client-supplied `X-Forwarded-For` is not trusted. Needed for the security log and the login rate limit, which comes after it. Hugo merges if it changes the Nginx or infrastructure config

Next, in this order, so the live site can be signed into sooner: demo accounts, then the front end needed to sign in, then the remaining back-end tasks, then the profile page and the exit check.
- [ ] Demo organisations and accounts (FR-A4): organisations A and B with an Org Admin and an Org User each, and a Super Admin. Fixed, public user names and password in the seed data, marked demo-only; each account flagged `is_demo`. Demo accounts cannot change their password, and cannot delete organisations or users (Super Admin included): enforced in Domain, so the delete endpoints added later inherit it. `GET /api/auth/demo-accounts` lists the five accounts when demo mode is on.
- [ ] Login page, auth store and HTTP client (SPEC 6.3): `BlankLayout`, access token in memory only, refresh on a 401 once with queued requests, logout in the header; MSW handlers for every auth endpoint.
- [ ] Menu, routes and permissions: the menu per role from SPEC 3.3 defined in code and filtered by the user's permissions; route guard (signed in and permission, otherwise `/403`); `v-permission`; a "Coming soon" page for menu entries whose feature is not built yet; a not-found page.
- [ ] Login rate limit (FR-A1): the built-in ASP.NET Core rate limiter on `POST /api/auth/login`: 10 attempts a minute per client IP and email, 30 a minute per client IP (fixed windows); over the limit returns 429 with problem details and `Retry-After`. Needs the forwarded-headers task first, so the IP is the real client's and not the proxy's.
- [ ] Change password (FR-A3): `POST /api/auth/change-password`; refused for demo accounts (their password is public).
- [ ] Security log (FR-L2): `security_log`, append-only; sign-in success and failure, sign-out and password change, with the real client IP and user agent; no screen.
- [ ] Audit log interceptor (FR-L1): `audit_log`, an EF Core `SaveChanges` interceptor recording who, when, entity and changed fields with old and new values; password and token hashes never recorded; no screen.
- [ ] View and edit users in the own organisation (FR-U1, FR-U2, partly): `GET /api/users`, `GET /api/users/{id}`, `PUT /api/users/{id}` (name) for the Org Admin; with the tenant isolation acceptance tests, SPEC 7.1 rules 1, 3 and 7: organisation A reads and updates organisation B's user with B's ID and gets 404, and B's row is unchanged; tests in `Integration.Tests/TenantIsolation`.
- [ ] Profile page with change password (FR-A3; not offered to demo accounts), and the five demo accounts on the login page with one-click sign-in, the Org Admin of organisation A pre-selected (SPEC 2.2 starts there) (FR-A4).
- [ ] README and docs: sign-in, demo accounts, roles; exit check on the live site for each of the five accounts.

## Open questions

- A suspended organisation (FR-T1, I2): may its users still sign in, and what happens to tokens already issued? SPEC does not say yet; sign-in does not check the organisation's status today (reviewer note on #26). Settle before FR-T1.

## Noted for later iterations

- FR-U1, when disabling a user is built: disabling an account revokes all its refresh tokens in the same transaction (decided for the refresh token task).
- `family_started_at` on `refresh_token` and `platform_refresh_token` is nullable only for the deploy that added it (expand first). A later migration fills any nulls with the family's earliest start (not each token's own issue time, which is later for a rotated token) and makes it NOT NULL (contract), once no version that leaves it empty is running.
- I6: daily reset of the demo data (the demo credentials are public, so anyone can change the demo organisations' data).

## Done: I0 Walking skeleton

Exit check: the empty app is live at a public URL and CI is green.

- [x] Repository with `SPEC.md`, `CLAUDE.md`, `docs/agent-log.md`, `.gitignore`, `.editorconfig`
- [x] .NET solution with Domain, Application, Infrastructure, Api projects and the three test projects
- [x] Architecture tests: layer references; no `DbContext` in controllers; no `IgnoreQueryFilters` outside `PlatformQuery`; no system clock in Domain
- [x] `GET /api/health` returning version and database status
- [x] Vue 3 + Vite + TypeScript app with Naive UI, router, Pinia, vue-i18n, layout with sidebar, light and dark theme
- [x] Mock mode with MSW (`npm run dev:mock`) and a "Mock data" badge
- [x] Home page that calls `/api/health`
- [x] Nginx image: static files, SPA fallback, `/api` and `/api/hubs` proxy, security headers
- [x] Docker Compose: postgres, api, nginx
- [x] GitHub Actions on pull requests: lint, type check, unit and architecture tests, build both images
- [x] GitHub Actions on main: push images to ghcr.io, deploy to Azure Container Apps (OIDC), Neon connection from secrets
- [x] README: what this is, how to run it, live URL
