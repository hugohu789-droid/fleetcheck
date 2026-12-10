# Front-end architecture

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

## 6. Front end

### 6.1 Stack

| Area | Choice | Why |
|---|---|---|
| Framework | Vue 3, Composition API, `<script setup>`, TypeScript | Required; typed and concise |
| Build | Vite | Fast dev server and builds |
| UI library | Naive UI | Written in TypeScript, built-in light and dark themes with theme overrides, full set of admin components, tree-shakable |
| Router | Vue Router 4 | Route guards, dynamic routes from the menu tree |
| State | Pinia (+ pinia-plugin-persistedstate for theme and settings) | Simple typed stores |
| HTTP | Axios with interceptors | Token refresh, error handling in one place |
| Charts | ECharts via vue-echarts | Works with both themes |
| Maps | Leaflet via vue-leaflet, with marker clustering | Free, light, works on phones; light and dark map tiles |
| Real time | @microsoft/signalr client | Matches the ASP.NET Core SignalR hub; automatic reconnect |
| Mock data | Mock Service Worker (MSW) | Mocks at the network level, so components and services do not change between mock and real mode |
| Utilities | VueUse (breakpoints, dark mode, storage) | Ready-made composables |
| Unit tests | Vitest + Vue Test Utils | Native to Vite |
| E2E tests | Playwright | Runs in CI against the built app |
| Lint and format | ESLint + Prettier | Consistent style |

(Alternative: Element Plus is more common in admin templates but weaker on phones. Naive UI is chosen for theming and TypeScript support.)

### 6.2 Structure (feature modules)

```
src/
  app/            app setup, router, plugins, global styles
  layouts/        AdminLayout (sidebar, header, breadcrumbs), BlankLayout (login)
  modules/        one folder per feature, each with its own pages, components, api, store, types, tests
    auth/  dashboard/  todos/  tenants/  users/  vehicles/  drivers/  maintenance/  costs/  usage/  telematics/  logs/
    classes/  rules/  announcements/  reports/  settings/  profile/
  shared/
    components/   PageHeader, DataTable (table on desktop, cards on phone), FormDrawer,
                  ConfirmButton, StatusTag, EmptyState, ChartCard, DictSelect
    composables/  useTable (paging, sorting, filters), useForm, usePermission, useDict, useBreakpoint
    directives/   v-permission
    api/          http client, error handling, typed endpoints
    utils/        dates (time zones), formatters
  mocks/          MSW handlers and seed data per module
```

### 6.3 Key behaviours

> **Demo v1 (Hugo, 2026-12-10):** mock first is dropped for Demo v1. Its features are built against the real API, with types generated from the OpenAPI document and no MSW handlers. The mock screens already built (organisations list and page, and the screens listed in `frontend/src/mocks/live/list.ts`) stay as they are, with their handlers and the sample-data banner, until their API tasks come after Demo v1.

- **Routing**: static routes for login and errors; protected routes added at login from the menu tree returned by the back end. A route guard checks login and permission, and sends users to `/403` if not allowed.
- **Tokens**: the access token is kept in memory (Pinia) and sent in the `Authorization` header. The refresh token is set by the back end as an `HttpOnly`, `Secure`, `SameSite=Strict` cookie, so JavaScript cannot read it. On a 401 the Axios interceptor calls `/auth/refresh` once, queues other requests while it refreshes, then retries them. This avoids storing tokens in `localStorage`, where any injected script could read them. It works because the front end and the API are served from the same origin (see section 11).
- **Mock switch**: `VITE_USE_MOCK=true` starts MSW and serves mock data for every call; `false` calls the real API at `VITE_API_BASE_URL`. A small badge shows "Mock data" when mock mode is on. Mock handlers use the same TypeScript types as the real API.
- **Mock first, then API**: for a feature whose API is not built yet, its API contract (paths, request and response fields, errors) is written in this SPEC first. The front end is built on MSW mocks of that contract, with hand-written temporary types marked as such (`docs/frontend.md`); when the API is built, the types are generated from OpenAPI and the temporary types deleted. On the live site, calls to built endpoints go to the server and only calls to endpoints not built yet are mocked, except a resource listed whole (below). A page that uses any mocked call shows a banner: sample data, not yet connected to the server, changes are lost on reload.
- **Mocked calls on the live site**: one file in the front end lists the endpoints not built yet, by method and path (with the resources listed whole, below), and on the live site MSW handles only those. Auth endpoints (`/api/auth/...`) are never mocked there, nor are built endpoints, except those of a resource listed whole (below), and any request not listed goes to the server. Writes to a mocked endpoint stay in the browser's memory. When the list is empty, the live build starts no MSW and unregisters the service worker an earlier build registered. A test checks that the live build mocks only the listed endpoints.
  - **A resource only partly built** (some of its endpoints built, others only in a contract, or built ones extended by a contract, 7.2) is listed whole: every endpoint its contract names is mocked on the live site until its task builds them all, so a page never mixes the server's data with sample data. The list marks such a resource "not finished" and names what is still to build (endpoints, and fields, filters or sort a contract adds to a built one); only its API task, once it has built all of them, removes the resource from the list. The users resource is listed this way until the user management task.
  - **No stale entry:** a second test reads the committed API description (`backend/openapi.json`, kept current by its snapshot test), comparing paths by their segments with any parameter name matching any other. A listed endpoint must not be in it, unless it belongs to a resource listed whole; and every endpoint in it under a resource listed whole must be on the list, so no call of that resource reaches the server while the rest is mocked. So when an API task builds an endpoint, the test fails until the list is updated.
- **The mock-only Super Admin**: in mock mode (`VITE_USE_MOCK=true`) only, `superadmin@mock.fleetcheck.test` signs in with the public mock password, so the Super Admin's mock screens can be reached; it is not listed on the sign-in page. It is the one exception to FR-A4's "no fixed password for a platform user": it exists only in the front end's mock handlers, never in the API, the seed or the live build, and a test checks that the live build does not contain it.
- **Theme**: Naive UI theme provider driven by a Pinia store; follows `prefers-color-scheme` until the user picks a theme; ECharts theme follows it.
- **Responsive**: breakpoints from VueUse; `DataTable` renders a table on desktop and a card list on phones; forms open in a drawer that is full width on phones.
