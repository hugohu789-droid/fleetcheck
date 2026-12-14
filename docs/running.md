# Running, checking and deploying

The details behind the short version in [`README.md`](../README.md).

## Run it

You need Docker. For development without containers, also the .NET 10 SDK and Node.js 24.

### The whole stack

```bash
docker compose up --build
```

Open http://localhost:8080 and sign in with a demo account (Docker Compose turns demo mode on). The dashboard shows the API version and whether the database is up.

This starts PostgreSQL, applies the database migrations (the one-shot `migrate` service), then starts the API and Nginx. Only Nginx is published (port 8080), as in production; PostgreSQL is also on `127.0.0.1:5432` for local tools. The database password is a local-only default; set `POSTGRES_PASSWORD` in a `.env` file (git-ignored) to change it. To have FleetAdmin, the Super Admin, locally, set `FLEETADMIN_EMAIL` and `FLEETADMIN_INITIAL_PASSWORD` there too (both or neither; see Deployment).

Receipts and photos can be added here, not on the live demo: `compose.yaml` sets `Files__Path`, and without it they are off. They are kept in the Docker volume `files`, beside the database's `pgdata`. `docker compose down` keeps both; `docker compose down -v` deletes both, with everything in them. The demo organisations' photos go earlier: when a visitor changed one of them, its data is written again at the next start of the API, and its photos are deleted with it.

### Front end alone, on mock data

```bash
cd frontend
npm ci
npm run dev:mock
```

Open http://localhost:5173 and sign in with a demo account. API calls are answered by [MSW](https://mswjs.io) handlers in `frontend/src/mocks`, and a "Mock data" badge shows on every page. The mock session lives in the page's memory, so a reload signs you out.

`npm run screenshots` takes the screenshots for a front-end pull request (`docs/design-system.md`, section 8): it starts mock mode on port 5175, signs in, and saves light and dark shots at 1440 px and 360 px to `frontend/screenshots/out/` (git-ignored). The first time, install its browser with `npx playwright install chromium`.

### Back end and front end in development

Start the database, then the API (it listens on http://localhost:5089):

```bash
docker compose run --rm migrate   # starts PostgreSQL and applies the migrations
ConnectionStrings__Default="Host=localhost;Port=5432;Database=fleetcheck;Username=fleetcheck;Password=local-dev-only" \
  dotnet run --project backend/src/FleetCheck.Api
```

In PowerShell, set the variable first: `$env:ConnectionStrings__Default = "Host=localhost;..."`.

Demo mode is off by default (`Demo:Enabled` in `appsettings.json`), so this API has no accounts to sign in with. To seed the five demo accounts, also set `Demo__Enabled=true`. Docker Compose and the live demo turn it on.

Access tokens need no signing key in Development, here or in Docker Compose: the API makes a random one when it starts, so access tokens stop working when it restarts (the refresh token, stored in the database, gets a new one). In any other environment the API does not start without `Jwt__SigningKey` (base64, at least 32 bytes).

Sign-in (`POST /api/auth/login`) returns a 15-minute access token and sets a 7-day refresh token in the `__Secure-fleetcheck-refresh` cookie (HttpOnly, Secure, SameSite=Strict, path `/api/auth`). `POST /api/auth/refresh` swaps it for a new access token and a new refresh token; a refresh token used twice ends that sign-in's whole token family. A sign-in lasts at most 30 days, however often it is refreshed; after that refresh returns 401 and the user signs in again. `POST /api/auth/logout` revokes it. Only a hash of each refresh token is stored. Chrome and Firefox treat `http://localhost` as secure, so the Secure cookie works there in Docker Compose; other browsers may not.

Demo mode (`Demo__Enabled`: off in `appsettings.json`, on in `compose.yaml` and the live demo's Container Apps settings in `infra/main.bicep`) writes two demo organisations, each with an Org Admin and an Org User, and a Driver in Kauri Freight, when the API starts, unless they are already there. It also writes each organisation's demo vehicles, with their records and readings, when it has none written by the seed, has fewer of them than the current demo set (an older version), or the last seed is more than 7 days old; that replaces all of the organisation's vehicles, including any a visitor added. All five share one public password, and `GET /api/auth/demo-accounts` lists them for the login page; both are in `backend/src/FleetCheck.Application/Demo/DemoAccounts.cs`. Their credentials are public, so demo accounts cannot change their password or delete organisations or users. Without the setting, nothing is written and the endpoint returns 404. Earlier versions also seeded a public Super Admin, `superadmin@demo.fleetcheck.test`: at every start, whatever the setting, the API disables it and revokes its refresh tokens once another active Super Admin (FleetAdmin) exists, and never deletes it (SPEC FR-A4). Running the API with `dotnet run` uses `appsettings.Development.json`, which leaves demo mode off; set `Demo__Enabled=true` to try the demo accounts there.

Once a day the API deletes refresh token rows 30 days after they expired or were revoked: each organisation's rows inside that organisation's tenant scope, then the Super Admin's. It runs when the API starts and every 24 hours after; with scale to zero it runs at least on each start. `Jobs__Enabled=false` switches background jobs off (the integration tests do, except the one that tests the job).

Then the front end, whose dev server forwards `/api` to the API:

```bash
cd frontend
npm run dev
```

## Checks

Run these before every push; CI runs the same on every pull request.

```bash
dotnet format backend/FleetCheck.sln --verify-no-changes   # back-end lint
dotnet build backend/FleetCheck.sln
dotnet test backend/FleetCheck.sln     # unit, architecture and integration tests (needs Docker)

cd frontend
npm run lint && npm run type-check
npm run test
```

The demo walkthrough, in a browser on the real app (not in CI; `docker compose up` first, then wait until the sign-in page lists the accounts):

```bash
cd frontend
npm run e2e                # E2E_BASE_URL=http://localhost:<port> for another port
```

The pull-request pipeline ([`.github/workflows/pr.yml`](../.github/workflows/pr.yml)) has four jobs: `backend` (lint, build, tests), `frontend` (lint, API types, type check, tests, build), `images` (builds both images, starts the stack and smoke-tests it through Nginx) and `infra` (compiles the Bicep).

### API contract

`backend/openapi.json` is the API contract, and the front end's TypeScript types are generated from it. After changing an endpoint or DTO:

```bash
UPDATE_OPENAPI_SNAPSHOT=1 dotnet test backend/FleetCheck.sln --filter OpenApiSnapshotTests
cd frontend && npm run api:types
```

Commit both files. CI fails if either is out of date.

## Deployment

Every merge to `main` runs [`.github/workflows/main.yml`](../.github/workflows/main.yml):

1. **checks**: the whole pull-request pipeline again, on the merged commit.
2. **publish**: builds both images and pushes them to `ghcr.io/<owner>/fleetcheck-api` and `fleetcheck-web`, tagged with the commit SHA.
3. **deploy**: signs in to Azure with OpenID Connect and deploys [`infra/main.bicep`](../infra/main.bicep) to the resource group `rg-fleetcheck`: a Container Apps environment (consumption plan) with one app, `fleetcheck-web`, of two containers: `web` (Nginx, public HTTPS) and `api` (no ingress of its own, reachable only from Nginx). It scales to zero, and one request wakes both. Before 2026-12-15 the API was an app of its own, `fleetcheck-api`, and a deploy does not delete it. Delete it by hand in Azure once the first deploy with one app has passed the smoke test and the client-address check below: it still holds the four secrets. Until then keep it, because the previous revision of `fleetcheck-web` calls it.
4. **smoke test**: calls `https://<web app>/api/health` until it returns 200 with the database up and this commit's version, for up to 5 minutes. It does not roll back: a new version takes traffic once Nginx is ready, also when the API cannot start. To go back, revert the merge commit, which deploys again.

Secrets are GitHub Actions secrets and never in the repository: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID` for the OIDC sign-in (a federated credential for the `main` branch, Contributor on the resource group; GitHub's subject includes the account and repository IDs: `repo:<owner>@<owner id>/<repo>@<repo id>:ref:refs/heads/main`), `NEON_CONNECTION_STRING`, `JWT_SIGNING_KEY`, `FLEETADMIN_EMAIL` and `FLEETADMIN_INITIAL_PASSWORD`. The connection string goes only into a Container Apps secret; the API accepts Neon's `postgresql://` URL as is.

`JWT_SIGNING_KEY` signs the access tokens (FR-A2). Anyone who has it can sign a token for any user, Super Admin included, so it exists only as this GitHub secret and as a Container Apps secret, read by the API as `Jwt__SigningKey`. Make it with `openssl rand -base64 48` (it must decode to at least 32 bytes). Changing it makes every access token invalid at once; clients with a refresh token then get a new access token signed with the new key, so it does not end their sessions. The deploy fails early if it is missing.

`FLEETADMIN_EMAIL` and `FLEETADMIN_INITIAL_PASSWORD` are FleetAdmin's, the Super Admin (SPEC FR-A4). No platform user is seeded with a password: at start-up the API creates FleetAdmin from these two, read as `FleetAdmin__Email` and `FleetAdmin__InitialPassword`, when no platform user has that email.
- **Rules.** Both or neither: with neither, nothing is created; with only one, or a bad value, the API does not start, and the deploy fails early with the same checks. The email may not be on `demo.fleetcheck.test`, the shared accounts' public domain, and the password is 8 to 256 characters.
- **Once created,** start-up never changes it: the password is not reset from the secret, and a disabled FleetAdmin is not re-enabled. Change the initial password on the profile page. After that the initial-password secret is never used again while FleetAdmin exists, so it may hold any other valid value.
- **Changing the email secret** creates a second Super Admin with the new email, with a warning in the log, and the first stays. That is also the way back in if FleetAdmin's password is lost.
- **FleetAdmin is created at the first start that reaches the database.** If the database is slow to wake on the first deploy, it appears after the next restart.

The images are public packages on ghcr.io, so Container Apps pulls them without registry credentials. New packages are private: after the first run pushes them, set each to public (package page, **Package settings**, **Change visibility**), then re-run the failed `deploy` job.

The first request after a quiet period is slow: the app and Neon start from zero. Nginx is ready before the API and answers 502 until then; the page repeats its first calls for up to 55 seconds.

### The client's address behind Nginx

Nginx decides the client's IP address and scheme and passes them to the API in `X-Forwarded-For` and `X-Forwarded-Proto`, one fresh value each; what the client sent in those headers is never passed on. In Azure, `TRUSTED_PROXY=0.0.0.0/0` (set in `infra/main.bicep`) makes Nginx take the rightmost `X-Forwarded-For` entry, the one Azure's ingress adds, and the ingress's `X-Forwarded-Proto`, which it overwrites ([Container Apps ingress, HTTP headers](https://learn.microsoft.com/en-us/azure/container-apps/ingress-overview)). Without it (Docker Compose), the client is the connecting address. The API reads those headers only from a private address, and only Nginx can reach it: in Azure from the same app, with Docker Compose on its network. `frontend/nginx/test-forwarded-headers.sh <web image>` checks the Nginx side; CI runs it. The login rate limit (10 attempts a minute per client IP and email, 30 per client IP; over it, 429 with `Retry-After`) is the first thing that reads the client IP, so that IP must be checked on the live site, straight after each change to this path. Deploying first and checking straight after was Hugo's decision on 2026-12-05 (PR #50); if the check fails, the rate limit is reverted at once. The check: from one network, sign in with wrong passwords until the API answers 429; then, within the same minute, sign in from another network (a phone on mobile data). If that is refused too, every client looks like one IP to the API. The scheme is not read by anything yet.
