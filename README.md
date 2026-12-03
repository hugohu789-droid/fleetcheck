# FleetCheck

FleetCheck is a multi-tenant fleet compliance web app. It works out which compliance rules (WoF, CoF, registration, RUC, the NSW safety check, licences) apply to each vehicle, based on where it is registered, its class and a few other facts, and warns before anything falls due.

It is an independent portfolio project, built to show how I work with AI coding agents on a real stack. It is not a commercial fleet system.

**Status:** iteration I0, the walking skeleton. The app shell, the health endpoint, CI and the container setup are in place; compliance features start in I1. See [`docs/iterations.md`](docs/iterations.md).

**Live demo:** not deployed yet. The URL will be added here once the Azure deployment task in I0 is done.

## Stack

| Part | Technology |
|---|---|
| Back end | ASP.NET Core (.NET 10), EF Core, PostgreSQL |
| Front end | Vue 3, TypeScript, Vite, Naive UI, Pinia, vue-i18n |
| Hosting | Nginx and API containers on Azure Container Apps, Neon PostgreSQL |
| Tests | xUnit, NetArchTest, Testcontainers; Vitest, Vue Test Utils |

The browser only ever talks to Nginx, which serves the Vue app and forwards `/api` to the API, so the app and the API share one origin ([SPEC 11.1](SPEC.md)).

## Run it

You need Docker. For development without containers, also the .NET 10 SDK and Node.js 24.

### The whole stack

```bash
docker compose up --build
```

Open http://localhost:8080. The home page shows the API version and whether the database is up.

This starts PostgreSQL, the API and Nginx. Only Nginx is published (port 8080), as in production; PostgreSQL is also on `127.0.0.1:5432` for local tools. The database password is a local-only default; set `POSTGRES_PASSWORD` in a `.env` file (git-ignored) to change it.

### Front end alone, on mock data

```bash
cd frontend
npm ci
npm run dev:mock
```

Open http://localhost:5173. API calls are answered by [MSW](https://mswjs.io) handlers in `frontend/src/mocks`, and a "Mock data" badge shows in the header.

### Back end and front end in development

Start the database, then the API (it listens on http://localhost:5089):

```bash
docker compose up -d postgres
ConnectionStrings__Default="Host=localhost;Port=5432;Database=fleetcheck;Username=fleetcheck;Password=local-dev-only" \
  dotnet run --project backend/src/FleetCheck.Api
```

In PowerShell, set the variable first: `$env:ConnectionStrings__Default = "Host=localhost;..."`.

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

The pull-request pipeline ([`.github/workflows/pr.yml`](.github/workflows/pr.yml)) has three jobs: `backend` (lint, build, tests), `frontend` (lint, API types, type check, tests, build) and `images` (builds both images, starts the stack and smoke-tests it through Nginx).

### API contract

`backend/openapi.json` is the API contract, and the front end's TypeScript types are generated from it. After changing an endpoint or DTO:

```bash
UPDATE_OPENAPI_SNAPSHOT=1 dotnet test backend/FleetCheck.sln --filter OpenApiSnapshotTests
cd frontend && npm run api:types
```

Commit both files. CI fails if either is out of date.

## Repository

| Path | What |
|---|---|
| `backend/` | .NET solution: Domain, Application, Infrastructure, Api, and the test projects |
| `frontend/` | Vue app, its Nginx image and config |
| `compose.yaml` | Local stack |
| [`SPEC.md`](SPEC.md) | What to build: requirements, rules, design |
| [`CLAUDE.md`](CLAUDE.md) | How the AI agents work in this repository |
| [`docs/iterations.md`](docs/iterations.md) | Current iteration and its tasks |
| [`docs/agent-log.md`](docs/agent-log.md) | Mistakes the agents made, how they were caught, and the guard added |

## Working with AI agents

The code is written with Claude Code, kept on track by the spec, the rules in `CLAUDE.md`, architecture tests and CI ([SPEC section 12](SPEC.md)). When an agent mistake gets through, it is fixed, a test or rule is added so it cannot come back, and it is recorded in [`docs/agent-log.md`](docs/agent-log.md).
