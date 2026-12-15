<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/brand/logo-on-dark.svg">
  <img src="docs/brand/logo.svg" alt="OdoKoru" height="96">
</picture>

**Simple fleet management for New Zealand businesses.**

A small fleet has to keep up with warrants (WoF), certificates (CoF), registration and road user charges, and each vehicle follows different rules. OdoKoru works out which rules apply to each vehicle, shows what is due next and why, and keeps the records, costs and drivers in one place.

**[Try the demo](https://fleetcheck-web.livelyocean-6feb5e03.australiaeast.azurecontainerapps.io)**: no account needed, choose **Try the demo** and sign in with one click. It sleeps when nobody is using it, so the first visit usually waits about 20 seconds, now and then up to a minute.

A walk through the demo in 84 seconds, with captions and no sound:

https://github.com/user-attachments/assets/addd5e3d-8c14-456f-b763-3fdee1680577

| .NET 10, EF Core, PostgreSQL | Vue 3, TypeScript, Naive UI | Docker, Nginx, Azure, GitHub Actions |
|---|---|---|

This is the **Public Edition**: a personal portfolio project by Hugo Hu, built with AI coding agents under rules and checks ([how that works](#working-with-ai-agents)). It runs on made-up data and has no customers. It is not connected with or endorsed by NZTA. The repository, its addresses and the demo accounts keep the project's first name, FleetCheck.

## What to try

Two minutes, with three people from the sign-in page:

1. **Olivia Admin** runs a freight company. Open the **Overdue** count, then the van behind it, KFT215. It shows the date, the record and the rule's source. Choose **Add WoF record**, enter today and a date a year from now, and save. The item turns OK, the dashboard count drops, and the to-do closes.
2. **Jack Driver** drives one of the vehicles, KFT202, and sees only that one. Add a fuel entry on its page. Sign in as Olivia again: the entry is on the Costs page and in the total.
3. **Bella Admin** runs a rental company, another organisation. None of Olivia's vehicles are there. Rental cars need a CoF instead of a WoF, the EV pays road user charges by distance, and two cars in Sydney follow New South Wales registration.

<p>
  <img src="frontend/src/modules/landing/assets/vehicle.jpg" alt="The page of the van whose WoF has run out, with the date, the reason, the source and a button to add a record" width="66%">
  <img src="frontend/src/modules/landing/assets/costs-phone.jpg" alt="The costs page on a phone, with the total and the latest fuel entries" width="24%">
</p>

**The demo is shared. Please use sample data only.** Other visitors can see what you add, and it may be reset at any time. It takes no photos and sends no e-mail ([`specs/demo-data.md`](specs/demo-data.md)).

<details>
<summary>The five demo accounts</summary>

| Account | Email | Role | Organisation |
|---|---|---|---|
| Olivia Admin | `orgadmin.a@demo.fleetcheck.test` | Organisation Admin | Kauri Freight |
| Oscar User | `orguser.a@demo.fleetcheck.test` | Organisation User | Kauri Freight |
| Jack Driver | `driver.a@demo.fleetcheck.test` | Driver | Kauri Freight |
| Bella Admin | `orgadmin.b@demo.fleetcheck.test` | Organisation Admin | Harbour Rentals |
| Ben User | `orguser.b@demo.fleetcheck.test` | Organisation User | Harbour Rentals |

All use the password `FleetCheck-demo-2026`. It is public on purpose: these accounts exist only in the demo. No Super Admin has a public password.

</details>

## What works, and what does not

**Built:** sign-in, organisations, users and custom roles, vehicles with their records, readings and photos, drivers and their licences, to-dos, the dashboard, maintenance and costs, and audit and security logs. Photos work on a local stack only.

**Not built:** e-mail reminders, import and export, announcements, usage, reports, telematics and payments. They are left out of the menu.

**Limits**

- Reminders come from the records people enter. They do not confirm that a vehicle may be driven.
- The rules cover what [`specs/compliance-engine.md`](specs/compliance-engine.md) lists. Plug-in hybrids pay road user charges, but the app cannot tell them from other hybrids yet, so it shows none for them.
- The app and the database stop when idle. While they sleep, no daily recalculation runs; it catches up at the next start.
- It is a demo, not a service for real fleet data. [Architecture](docs/architecture.md#what-this-is-not-ready-for) says what is missing for that.
- Tested in Chromium, at 360 to 1920 px. Not tested in Safari or Firefox, on a real phone, or with a screen reader.

## How it is built

```mermaid
flowchart LR
  user["Browser<br/>Vue 3 app"] -- "HTTPS, one origin" --> web["Nginx<br/>static files, /api proxy"]
  web -- "internal only" --> api["ASP.NET Core API<br/>Domain, Application, Infrastructure, Api"]
  api -- "EF Core" --> db[("PostgreSQL")]
```

| Question | Short answer | More |
|---|---|---|
| How are the rules worked out? | A pure function of the vehicle, its records, the latest reading and today's date. Each rule cites its source | [Section 5](docs/architecture.md#5-working-out-what-is-due) |
| What keeps two organisations apart? | The organisation comes from the token only. Reads are filtered, every update and delete matches the organisation, and tests forge requests against both | [Section 3](docs/architecture.md#3-keeping-organisations-apart) |
| How does sign-in work? | A 15-minute access token in memory, and a refresh token in an HttpOnly cookie, replaced at each use | [Section 4](docs/architecture.md#4-sign-in-and-sessions) |
| Who may do what? | Each endpoint names a permission. Roles are sets of permissions that an organisation can change, and a driver is limited to assigned vehicles | [`specs/roles-and-permissions.md`](specs/roles-and-permissions.md) |
| How does it reach production? | A merge to `main` runs every check again, publishes two images, migrates the database, deploys with Bicep and tests the live address | [Section 6](docs/architecture.md#6-from-pull-request-to-production) |
| What did these choices cost? | A table of problems, choices, costs and where to check each | [Decisions](docs/architecture.md#decisions-and-what-they-cost) |

## Run it

You need Docker and nothing else:

```bash
docker compose up --build
```

Open http://localhost:8080 when the containers are up, and choose **Try the demo**. Everything runs on your machine, photos included, with the demo data and no keys or accounts to set up. `docker compose down` stops it and keeps the data.

[`docs/running.md`](docs/running.md) has the rest: development without containers, mock mode, settings, the API contract, deployment and secrets.

## Tests

```bash
dotnet test backend/FleetCheck.sln                      # needs Docker and the .NET 10 SDK
cd frontend && npm ci && npm run lint && npm run type-check && npm run test   # needs Node.js 24
npm run e2e                                             # the demo in a browser, against docker compose up
```

| Suite | What it checks |
|---|---|
| Domain (xUnit) | Each rule and its edges: the expiry day, the day after, the last kilometre |
| Architecture (NetArchTest, Roslyn) | Layers, no clock in Domain, a permission on every endpoint, where the organisation filter may be switched off |
| Integration (Testcontainers) | The API on a real PostgreSQL: cross-organisation requests, permissions, races, the demo's limits |
| Front end (Vitest) | Pages and forms against a fake API |
| Browser (Playwright) | The path above on the real app, from 360 to 1920 px, light and dark |

CI runs all but the last on every pull request, and builds and starts both images.

## Working with AI agents

The code is written with Claude Code. Hugo writes the specification and the rules, decides what is built, and merges the risky changes. The rules that matter are tests, not only text: an agent cannot merge code that breaks a layer, leaves out a permission or switches off the organisation filter.

- [`docs/how-i-work-with-agents.md`](docs/how-i-work-with-agents.md): the way of working, and what went wrong.
- [`docs/agent-log.md`](docs/agent-log.md): the agents' mistakes, how each was caught, and the guard added.
- [`CLAUDE.md`](CLAUDE.md): the rules the agents work under.

## Repository

| Path | What |
|---|---|
| `backend/` | .NET solution: Domain, Application, Infrastructure, Api, and the tests |
| `frontend/` | Vue app, its Nginx image, and the browser tests |
| `infra/`, `compose.yaml` | Azure infrastructure (Bicep), and the local stack |
| [`SPEC.md`](SPEC.md), `specs/` | What to build, one file per feature |
| [`docs/architecture.md`](docs/architecture.md) | Diagrams and decisions |
| [`docs/iterations.md`](docs/iterations.md) | What is done, what is next, known issues |
| [`CHANGELOG.md`](CHANGELOG.md) | Changes by version |

## Licence and contributions

**Source available, not open source.** Copyright (c) 2026 Hugo Hu. The [LICENSE](LICENSE) decides; in short:

- **Free:** your own learning, non-commercial research, and evaluation (recruitment or technical) with made-up data. Anyone may visit the public demo.
- **Written permission first:** everything else, including any real use in an organisation, charities included, commercial use, and training AI models. [COMMERCIAL-LICENSING.md](COMMERCIAL-LICENSING.md) says how to ask, or write to hugo.hu.789@gmail.com.

Third-party parts keep their own licences: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Reports of bugs are welcome as GitHub issues, without personal or fleet data; please ask before writing code ([CONTRIBUTING.md](CONTRIBUTING.md)). Report a security problem privately ([SECURITY.md](SECURITY.md)).

The name and logo are not registered trade marks, and the licence gives no right to use them.
