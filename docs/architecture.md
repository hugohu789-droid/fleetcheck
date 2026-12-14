# Architecture

How the app is built, what is in place today, and why. Every box in these diagrams exists in the code or in `infra/`. What is specified but not built (telematics, subscriptions, e-mail) is left out; [`docs/iterations.md`](iterations.md) lists it.

The specification is in [`SPEC.md`](../SPEC.md) and `specs/`. The rules the code must follow are in [`docs/core-rules.md`](core-rules.md).

## 1. The whole system

```mermaid
flowchart LR
  user["Browser<br/>Vue 3 app"]
  subgraph azure["Azure Container Apps"]
    web["web<br/>Nginx: static files, /api proxy"]
    api["api<br/>ASP.NET Core, .NET 10"]
  end
  db[("PostgreSQL<br/>Neon")]
  user -- "HTTPS, one origin" --> web
  web -- "/api, internal only" --> api
  api -- "EF Core" --> db
```

The browser talks to Nginx only. The app and the API share one origin, so there is no CORS, and the refresh cookie can be `SameSite=Strict`. `docker compose up` runs the same two images with a local PostgreSQL.

## 2. Back-end layers

```mermaid
flowchart TD
  Api["Api<br/>controllers, sign-in, jobs, start-up"]
  Infra["Infrastructure<br/>EF Core, queries, writes, files, seeding"]
  App["Application<br/>use cases, permissions, validation"]
  Domain["Domain<br/>entities, compliance rules, to-do rules"]
  Api --> App
  Api -. "registration only" .-> Infra
  Infra --> App
  Infra --> Domain
  App --> Domain
```

Domain references nothing: no database, HTTP, logging or clock. `FleetCheck.Architecture.Tests` fails the build when a layer reaches where it may not, when a controller uses the database, or when Domain reads the system clock.

The front end is split by feature (`frontend/src/modules/<feature>`). A module may use another only through its `index.ts`, which ESLint checks. Its API types are generated from `backend/openapi.json`, and CI fails when the two differ.

## 3. Keeping organisations apart

```mermaid
flowchart TD
  req["Request with an access token"] --> tenant["ICurrentTenant<br/>organisation from the token only"]
  tenant --> read{"Read or write?"}
  read -- read --> filter["Global query filter<br/>adds tenant_id = current"]
  read -- write --> own["Ownership interceptor<br/>sets or checks tenant_id"]
  own --> where["UPDATE and DELETE<br/>match id, tenant_id and row version"]
  filter --> scope["VisibleVehicles<br/>a driver: assigned vehicles only"]
  scope --> found{"Found?"}
  found -- no --> nf["404, the same as for an unknown ID"]
  found -- yes --> ok["Answer"]
  where --> pg[("PostgreSQL")]
  filter --> pg
```

All organisations share one database, and each row of theirs has a `tenant_id`. One layer is easy to forget, so there are several:

- **The organisation never comes from the request.** It comes from the token. A test fails when a request type has a tenant field. The only exception is the Super Admin's own endpoints, which name the organisation in the route.
- **Reads** are filtered for every tenant-owned entity. With no organisation in context, the code throws; it does not return everything.
- **Writes** carry `tenant_id` in the `WHERE` clause, so a forged update with a real record ID and row version changes nothing.
- **The filter can be switched off in two classes only**, `PlatformQuery` and `SignInLookup`. An architecture test finds any other.
- **Background jobs** run once per organisation, inside its scope.

The cross-tenant tests are in `backend/tests/FleetCheck.Integration.Tests/TenantIsolation`, on a real PostgreSQL.

## 4. Sign-in and sessions

```mermaid
sequenceDiagram
  participant B as Browser
  participant A as API
  participant D as PostgreSQL
  B->>A: POST /api/auth/login
  A->>A: rate limit, then password check
  A->>D: store hash of the refresh token
  A-->>B: access token (15 min) and refresh cookie (7 days)
  Note over B: access token in memory only
  B->>A: request with the access token
  A->>A: permission policy, then organisation filter
  A-->>B: data
  B->>A: POST /api/auth/refresh (cookie)
  A->>D: revoke the old token, store the new hash
  A-->>B: new access token and new cookie
  Note over A,D: an old refresh token used again ends the whole sign-in
```

- The refresh cookie is `HttpOnly`, `Secure`, `SameSite=Strict` and limited to `/api/auth`. A sign-in lasts 30 days at most.
- Every endpoint names a permission, or is on a short list that a test checks. Roles are sets of permissions, and each organisation can make its own. The menu follows the permissions, but the API decides.

## 5. Working out what is due

```mermaid
flowchart LR
  facts["Vehicle facts<br/>weight, use, fuel, region"] --> engine
  records["Records<br/>printed expiry, RUC end"] --> engine
  reading["Latest odometer reading"] --> engine
  today["Today in the<br/>organisation's time zone"] --> engine
  engine["ComplianceEngine<br/>pure function"] --> items["Due items<br/>status, date or distance, reason, source"]
  items --> status["Vehicle status<br/>the worst item"]
  items --> todos["To-dos<br/>opened and closed"]
  items --> dash["Dashboard and list"]
```

- The engine takes the date as an input, so every edge (the expiry day, the day after, 30 days before) is a plain unit test.
- A date and a distance are separate limits and are never compared. A missing record or reading is `unknown`, never `ok`.
- A printed expiry date is never recalculated.
- Results are stored. They are written again in the same transaction as a change to the vehicle or its records, and once a day for the passing of time.
- Each rule names its source and the day it was checked. The app repeats what people enter: it does not confirm that a vehicle may be driven.

## 6. From pull request to production

```mermaid
flowchart LR
  pr["Pull request"] --> checks
  subgraph checks["Four checks"]
    be["backend<br/>format, build, tests"]
    fe["frontend<br/>lint, types, tests, build"]
    im["images<br/>start the stack, smoke test"]
    inf["infra<br/>compile the Bicep"]
  end
  checks --> merge["Merge to main"]
  merge --> again["The same checks again"]
  again --> publish["Push images<br/>tagged with the commit"]
  publish --> migrate["Migrate the database"]
  migrate --> deploy["Deploy"]
  deploy --> smoke["Smoke test<br/>the live address"]
```

**A merge to `main` deploys.** The pipeline signs in to Azure with OpenID Connect, so no cloud password is stored. The browser walk through the demo (`npm run e2e`) is not in CI; it is run locally before a release.

## 7. Running in Azure

```mermaid
flowchart TB
  gh["GitHub Actions"] -- "OIDC, Bicep" --> rg
  ghcr["ghcr.io<br/>public images"] --> rg
  subgraph rg["Resource group, Australia East"]
    subgraph env["Container Apps environment"]
      subgraph app["fleetcheck-web, one app, 0 to 1 replica"]
        web["web: Nginx<br/>public HTTPS"]
        api["api: ASP.NET Core<br/>reached only by Nginx"]
        web --> api
      end
    end
    logs["Log Analytics<br/>daily cap"]
    env --> logs
  end
  api --> neon[("Neon PostgreSQL")]
```

Secrets are Container Apps secrets, filled from GitHub. The app and the database stop when nobody uses them, which is why the first request is slow. The two containers are one app so that they wake together; the page is ready first, and asks again until the API answers.

## Decisions and what they cost

| Problem | Choice | Cost | Where to check |
|---|---|---|---|
| Keep organisations apart on a small budget | One database, with a filter, a write check and tests in CI | A fault in shared code could reach every organisation, so there are several layers. There is no separate backup for one organisation | `TenantIsolation/`, `QueryFilterTests`, `PlatformQueryCallerTests` |
| Lists and the dashboard need the status of every vehicle | Store due items; recalculate with each write and once a day | Stored results can be stale: while the app sleeps no daily job runs, and it catches up at the next start | `ComplianceRecalculation`, `Integration.Tests/Vehicles` |
| A stolen token should not last | Short access token in memory, refresh token in a cookie, replaced at each use | Signing out elsewhere takes up to 15 minutes to reach an access token. A reload needs one more call | `Integration.Tests/Auth` |
| A demo that costs almost nothing | Scale to zero, one replica | A slow first request. A new version takes traffic when Nginx is ready, so for some seconds, or when the API cannot start, the page is there without the API. The rate-limit counters are in memory and correct for one replica only | `infra/main.bicep`, `LoginRateLimit.cs` |
| Anyone may change the shared demo | Dates counted from today; changed demo data is written again at the next start | Visitors can see each other's changes until then | `DemoSeedingTests`, `DemoLimitsTests` |
| No real photos on a public site | Files are off outside development when demo mode is on, on the server | The feature can be seen only on a local stack | `DemoLimitsTests` |
| Front end and API drift apart | A committed OpenAPI file, with types generated from it | One extra command after an API change | `OpenApiSnapshotTests`, the `frontend` job |
| Tests that pass on a fake database | Integration tests on real PostgreSQL in Docker | The suite takes minutes, not seconds | `PostgresFixture.cs` |

## What this is not ready for

The public site is a demo and is not set up for real customers' data. Missing for that: a separate environment, a practised restore from backup, e-mail, recovery of a lost password, import and export, monitoring with someone to answer it, and an independent security review.
