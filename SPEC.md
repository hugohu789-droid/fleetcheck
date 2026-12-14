# OdoKoru: System Specification (index)

OdoKoru is a multi-tenant fleet compliance platform. It works out which compliance rules apply to each vehicle, based on where it is registered, its class and a few other facts, and warns before anything falls due. It is an independent portfolio project modelled on the problem BONNET describes, built on .NET, Vue 3 and PostgreSQL to show how I work with AI coding agents. It is not a commercial fleet system and is not presented as one.

The spec is split into one short file per feature under `specs/` (Hugo, 2026-12-10), so an agent reads only what its task needs. Section numbers and requirement IDs are unchanged, so "SPEC 7.1" or "FR-C4a" still names the same text; this table says which file holds it.

**Current goal: organisations, users and roles** (`docs/iterations.md`), after Demo v1. Demo v1's features have a "Demo v1" part in their file: what it does, the API and the acceptance criteria. Where that part differs from older text in the same file, the Demo v1 part wins.

| Section | File |
|---|---|
| 1 Business problem, 2 Scope and phases (2.1 demo release scope, 2.2 demo story), 14 Decisions, 15 Coverage of the job ad | [specs/overview.md](specs/overview.md) |
| 3 Roles and permissions (3.4 organisation roles) | [specs/roles-and-permissions.md](specs/roles-and-permissions.md) |
| 4.1 Authentication | [specs/auth.md](specs/auth.md) (frozen) |
| 4.2 Organisations and subscriptions; 7.2 contracts for organisations, subscription and payments | [specs/organisations-and-subscriptions.md](specs/organisations-and-subscriptions.md) (organisations: current; subscriptions and payments: frozen) |
| 4.3 Users; 7.2 contract for users | [specs/users.md](specs/users.md) (current) |
| 4.4 Jurisdictions and vehicle classes; 8.2 class defaults and copies | [specs/jurisdictions-and-classes.md](specs/jurisdictions-and-classes.md) |
| 4.5 Vehicles and drivers; 7.2 vehicles contract; 8.4 extra attributes | [specs/vehicles.md](specs/vehicles.md) (Demo v1) |
| 4.6 Compliance engine; 9 Rule packs (9.0 NZ, 9.1 NSW) | [specs/compliance-engine.md](specs/compliance-engine.md) (Demo v1) |
| 4.7 Dashboards; 7.2 dashboard contract | [specs/dashboard.md](specs/dashboard.md) (Demo v1) |
| 4.8 To-dos; 7.2 to-dos contract | [specs/todos.md](specs/todos.md) (Demo v1) |
| Public page and registering interest | [specs/landing.md](specs/landing.md) |
| Demo data and README for Demo v1 | [specs/demo-data.md](specs/demo-data.md) (Demo v1) |
| 4.9 Maintenance, costs and usage | [specs/maintenance-and-usage.md](specs/maintenance-and-usage.md) |
| 4.10 Telematics | [specs/telematics.md](specs/telematics.md) |
| 4.11 System logs | [specs/system-logs.md](specs/system-logs.md) |
| 4.12 Announcements | [specs/announcements.md](specs/announcements.md) |
| 4.13 Reports, 4.14 System settings | [specs/reports-and-settings.md](specs/reports-and-settings.md) |
| 5 Non-functional requirements | [specs/non-functional.md](specs/non-functional.md) |
| 6 Front end (6.1 stack, 6.2 structure, 6.3 key behaviours, mock mode) | [specs/frontend-architecture.md](specs/frontend-architecture.md) |
| 7 Back end, 7.1 Tenant isolation, 7.2 API conventions | [specs/backend-architecture.md](specs/backend-architecture.md) |
| 8 Database design (8.1 main tables, 8.3 data dictionary) | [specs/data-model.md](specs/data-model.md) |
| 10 Testing, 11 Deployment and CI/CD, 12 How the agents are kept on track | [specs/testing-and-deployment.md](specs/testing-and-deployment.md) |
| 13 Iteration plan | [specs/releases.md](specs/releases.md) |

"Frozen" parts describe platform work not planned yet (`docs/iterations.md`, Later).
