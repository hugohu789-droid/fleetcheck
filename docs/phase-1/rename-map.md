# Rename map: FleetCheck to OdoKoru

What carries the new name, what keeps the old one, and why. Phase 1 changes names that people see. Technical names stay, because changing them breaks links, sessions or deployments for no gain to a user.

**Status of the name.** OdoKoru is a working name. It is not registered, and no official check has been done (see "Name checks"). Nothing may say or suggest otherwise.

## 1. Names people see: changed

| Where | Now from |
|---|---|
| Every text in the app: sign-in, sidebar, phone menu, errors, empty states, coming soon, hints | `frontend/src/shared/brand.ts`, through `app/locales/en.ts` |
| Page title, description and application name | `brand.ts`, written into `index.html` by the build |
| Wordmark and its accessible name | `shared/components/BrandMark.vue` |
| Browser icon | `frontend/public/favicon.svg`, drawn for this project |
| The API's message for a suspended organisation | Names no product: "Contact support." |
| README, `SPEC.md`, `specs/`, `docs/design-system.md`, `docs/how-i-work-with-agents.md` | The text itself |

There are no e-mail templates and no exports yet, so nothing to change there.

## 2. Technical names: kept

| Name | Where | Why it stays |
|---|---|---|
| `FleetCheck.*` solution, projects, namespaces, assemblies, `FleetCheckDbContext` | `backend/` (over 400 files) | No user sees them; the API description's title comes from the assembly |
| `fleetcheck-frontend` | `frontend/package.json` | Private package, never published |
| `fleetcheck-api`, `fleetcheck-web` | GHCR images, Container Apps | Deployment and the live address depend on them |
| `rg-fleetcheck` and other Azure names | `infra/main.bicep`, `main.yml` | Renaming means making new resources |
| `repo:...fleetcheck...` OIDC subject | GitHub and Azure | Sign-in from the pipeline would stop |
| `fleetcheck` database, user, Compose project, volumes `files` and `pgdata` | `compose.yaml` | Existing local data would seem to vanish |
| Migration history, `FleetCheck:AuditHidden` annotation | `Persistence/` | A merged migration is never edited |
| `__Secure-fleetcheck-refresh` cookie | `Api/Auth` | Everyone would be signed out |
| JWT issuer and audience | `Api/Auth` | Tokens in use would be refused |
| `urn:fleetcheck:problem:*` | API errors, read by the front end | Part of the API contract |
| `/api/...` paths, browser storage keys | API, front end | Contract; they do not hold the name |
| `@demo.fleetcheck.test`, password `FleetCheck-demo-2026` | `DemoAccounts.cs`, mocks, README, sign-in page | Accounts already in databases use them. A visitor can see these two: the known exception |
| `CLAUDE.md`, `.claude/` | Agent rules | They describe the repository, and only Hugo changes them |

## 3. History: kept

`docs/agent-log.md`, `docs/archive/`, Git history, pull requests and old screenshots describe what happened under the old name.

## 4. Outside this repository: not touched

The GitHub repository, its name, address and description; the live site's address; the public images; the Azure resources. The live site shows the old name until a release is approved.

## 5. Later, a technical rename (not planned, not done)

In this order, each step released and checked alone:

1. **Problem types.** The front end accepts both prefixes first, then the API changes. Roll back: the API goes back.
2. **Demo e-mail domain and password.** The seeder changes the existing accounts. Old printed instructions stop working. Roll back: change them again.
3. **Cookie name.** Read both for 30 days (the longest sign-in), write the new one. Without that, everyone signs in again. Roll back: write the old one.
4. **.NET solution, namespaces, npm package.** One mechanical change with nothing else in it, when no branch is open. Roll back: revert it.
5. **Images and Azure.** Push under both names, create the new apps beside the old, then move traffic. The address changes unless a domain of our own is in use first. Roll back: traffic back to the old apps.
6. **Repository.** GitHub redirects the old address for as long as no one reuses the name. Change the OIDC subject in Azure first, or the pipeline cannot sign in. Roll back: rename it back.
7. **Database and volumes.** Copy to the new name and keep the old until checked. Little reason to do it at all.

## 6. Name checks before release

| Check | Result |
|---|---|
| ONECheck (names, domains, social accounts) | Not checked |
| IPONZ Trade Mark Check, classes 9 and 42 | Not checked |
| Companies Register | Not checked |
| Domain (`.co.nz`, `.nz`, `.com`) | Not checked |
| Same trade (fleet software, odometer apps) | Not checked |
| Near spellings (Odokoru, Odo Koru, OdoKuru, Odocoru) | Not checked |
| Use of the word "koru", a Māori design motif and word: advice on respectful use | Not checked |

An empty web search is not a cleared trade mark.
