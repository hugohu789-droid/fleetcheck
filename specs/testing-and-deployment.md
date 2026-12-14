# Testing, deployment and how the agents are kept on track

Part of the product spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

## 10. Testing

| Level | Tools | What |
|---|---|---|
| Back-end unit | xUnit (its built-in asserts) | Rule engine and every rule, validation, permission mapping, telematics adapters, odometer conflict rules (newer wins, lower rejected, manual override), simulator (same seed gives the same trip; odometer only increases), vehicle state (moving, idle, parked, offline) |
| Architecture | NetArchTest | Layer dependencies; rules only in Domain; controllers do not use DbContext directly |
| Back-end integration | xUnit, WebApplicationFactory, Testcontainers (PostgreSQL) | API endpoints, auth, tenant isolation acceptance tests (7.1), migrations, webhook signature, timestamp window, duplicate and late events (FR-G2b), SignalR: a user receives only their own organisation's vehicles |
| Front-end unit | Vitest, Vue Test Utils | Shared components, composables, stores, permission directive, router guard |
| End to end (system) | Playwright | Login per role, menus per role, announcement dialog, add a vehicle and see its due items, close a to-do, theme switch, phone viewport |

xUnit's built-in asserts are used instead of FluentAssertions: from version 8, FluentAssertions needs a paid licence for commercial use.

Coverage target: 80% for the Domain project; key paths covered elsewhere.

## 11. Deployment and CI/CD

| Part | Service |
|---|---|
| Database | Neon PostgreSQL, free plan. Separate branches for `main` and pull-request previews |
| Back end | Azure Container Apps (consumption plan, monthly free grant, scale to zero), in the same app as the front end, so that one request wakes both |
| Front end | The same Container App: an Nginx container that serves the built Vue app and forwards `/api/*` to the back end (see 11.1) |
| Images | GitHub Container Registry (`ghcr.io`), public images built from the public repository |
| Secrets | GitHub Actions secrets and Azure Container Apps secrets; never in the repository |
| Azure login from CI | OpenID Connect (federated credentials), so no Azure password is stored in GitHub |

### 11.1 How the front end talks to the back end

The Vue app is a static site. It is served by an **Nginx container** that also acts as a reverse proxy:

```
Browser --https--> Nginx container (public ingress)
                     /          -> static files (index.html, js, css), SPA fallback to index.html
                     /api/*     -> back-end container in the same app (no ingress of its own, not reachable from the internet)
                     /api/hubs/* -> back-end SignalR hub (WebSocket upgrade passed through)
```

Nginx must pass WebSocket upgrades for `/api/hubs/` (`proxy_http_version 1.1`, `Upgrade` and `Connection` headers, longer read timeout). The webhook path `/api/telematics/` is the only API path meant for external systems.

Why this design:
- **Same origin.** The browser sees one domain for the app and the API, so the `HttpOnly` refresh-token cookie with `SameSite=Strict` works, and no CORS setup is needed.
- **The API is not exposed.** The back end has no ingress; only Nginx, in the same Container App, can reach it.
- **One place for web settings**: gzip, long cache headers for hashed assets, no cache for `index.html`, security headers (Content-Security-Policy, X-Frame-Options, Referrer-Policy).

Why not Azure Static Web Apps: on the free plan the static site and the API would be on different domains. A refresh-token cookie would then be a third-party cookie, which browsers increasingly block, and the API would have to be public with CORS. Linking a back end to Static Web Apps needs the paid plan.

In local development, Vite's dev server proxies `/api` to the local back end in the same way, and Docker Compose runs the same Nginx image.

### 11.2 Pipelines (GitHub Actions)
1. **Pull request**: lint, type check, unit tests (back end and front end), architecture tests, integration tests with Testcontainers, build both images. Results shown on the PR.
2. **Merge to main**: all of the above, push images to `ghcr.io` tagged with the commit SHA, run EF Core migrations against Neon (migration bundle), deploy to Azure Container Apps, then run Playwright smoke tests against the live URL.
3. **Nightly**: full Playwright suite against the live demo.

Notes: map tiles come from a free tile provider with attribution shown (OpenStreetMap-based tiles; the public OpenStreetMap tile servers are only for light use, so a free-tier tile provider key may be needed). Reverse geocoding results are cached. With scale to zero, the first request after idle is slow (the Container App and Neon wake up). The demo login page should say so. Check the current free limits of Neon and Azure before going live.

## 12. How the agents are kept on track

1. This `SPEC.md` and `CLAUDE.md` (conventions, layer rules, testing rules, definition of done) are written before any code.
2. Work is split into small slices (one requirement at a time). Each slice starts with tests from the spec.
3. Architecture tests, tenant-isolation tests and lint rules fail the build if an agent breaks a convention.
4. Every change is reviewed and run before it is merged.
5. When an agent mistake gets through, I fix the code and add a test or a rule so it cannot happen again, and log it in `docs/agent-log.md`.

This section is the plan. The evidence is what gets shown: each `agent-log.md` entry links to the commit with the mistake, the test or rule that now catches it, and the fix. By the end of the demo release the log should hold at least a few real entries, and the README points to the best one.
