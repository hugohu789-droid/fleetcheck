# Front-end coding standards

How front-end code is written. `CLAUDE.md` lists the front-end rules in short; this file says how they look in code. How the app looks (colour tokens, type, layout, menu, core screens) is in `docs/design-system.md`; where the two overlap, this file wins. Rules marked **Checked** fail `npm run lint` when broken (`frontend/eslint.config.js`); the others are checked in review and by tests.

Shared components and composables named here (`PageState`, `EmptyState`, `StatusTag`, `useTable`, `useForm`, `formatDate`) are added by the first task that needs them (SPEC 6.2), not before.

## Pages

- **Every page handles four states**: loading, error, empty and success. Use the shared `PageState` component (a spinner while loading, an error with a retry button, `EmptyState` when there is nothing to show) instead of writing the states again in each page.
- **List pages follow one pattern**, through the shared `useTable` composable:
  - Paging, sorting and filtering happen on the server. The page sends `page`, `pageSize` (at most 100), the sort and the filters, and the API returns `{ items, total, page, pageSize }` (`docs/backend.md`).
  - The page, page size, sort and filters are kept in the URL query, so a list can be bookmarked, shared and restored with the back button.
  - `DataTable` shows a table on desktop and cards on a phone (SPEC 6.3).
- Pages work at 360 px wide (NFR-1).
- The sidebar becomes a drawer below 1024 px (the `lg` breakpoint; `docs/design-system.md`, 4.2).

## Forms

- **Client rules mirror the back-end validators**: the same required fields, lengths and ranges as the FluentValidation validator for that request. The client check is for speed; the back end is the real check.
- **Server field errors are shown under their inputs.** A 400 response is RFC 7807 problem details with an `errors` object keyed by the field's camelCase path (`displayName`, `address.city`, `items[0].name`; `docs/backend.md`); the shared `useForm` composable maps each key to the input with that name. Errors that match no input are shown at the top of the form.
- **The submit button is disabled while saving** (and shows it is loading), so a form cannot be sent twice.
- Forms open in `FormDrawer`, full width on a phone (SPEC 6.3).

## Data and state

- **Server data is fetched in module composables** (`modules/<feature>/composables/useVehicles.ts`), which call the module's `api/` functions. Components call composables, never the HTTP client.
- **Only `shared/api` imports axios.** Everything else uses the shared `http` client, which adds the token, refreshes it and maps errors in one place. **Checked** (`no-restricted-imports`).
- **Pinia only for state shared across pages**: auth (user, permissions, the access token), theme, the current organisation. Data that belongs to one page stays in that page's composable.
- **A module does not import another module's internals.** It may import `shared/`, and another module only through that module's `index.ts` (`@/modules/vehicles`), never a path inside it (`@/modules/vehicles/api/vehicles`, `../../vehicles/...`). Inside a module, use relative paths. **Checked** (`no-restricted-imports`, one entry per module folder, found when ESLint starts).

## Dates

- **Calendar dates stay strings** in `YYYY-MM-DD` form, as the API sends them (expiry, first registration, effective dates). Never turn one into a JavaScript `Date`, because a `Date` is an instant and the day shifts with the browser's time zone. `new Date('2026-11-01')` is midnight UTC, shown as 31 October in a browser west of UTC. A date picked as local midnight in Auckland, `new Date(2026, 10, 1)`, becomes `2026-10-31T11:00:00Z` when sent with `toISOString()`. Compare and sort the strings themselves; `YYYY-MM-DD` sorts correctly.
- **Event times** (readings, sign-ins, audit entries) are ISO 8601 UTC strings from the API, shown in the organisation's time zone.
- **One shared formatter** in `shared/utils/dates.ts` (`formatDate`, `formatDateTime`) turns both into display text. Pages never format dates themselves.

## Statuses and colours

- **One `StatusTag` component for every status.** Its colour comes from the theme, through the Naive UI tag type, so light and dark both work:

  | Status | Colour |
  |---|---|
  | Needs review, overdue, not road legal | red (`error`) |
  | Due soon | orange (`warning`) |
  | OK | green (`success`) |
  | Unknown (missing data) | grey (`default`) |

- **No hard-coded colours in pages or components** (`#c00`, `red`, `rgb(...)`). Use the theme (Naive UI component types, `useThemeVars()`). Only the theme file defines colours. Test files may hold hex values as expected results (Hugo, 2026-12-05); the rule is for application code.

## Security

- **No `v-html`.** Vue escapes text in `{{ }}`; `v-html` does not, and is the easy way to let a script in. Markdown (announcement bodies, FR-N2) is rendered by a sanitising component when it is needed. **Checked** (`vue/no-v-html`).
- **Tokens only in memory**: the access token lives in the auth store and is never written to `localStorage` or `sessionStorage`; the refresh token is an `HttpOnly` cookie that JavaScript cannot read (SPEC 6.3). **Checked**: application code may not use `localStorage` or `sessionStorage` at all, and only the stores on an allow-list (the theme store; settings later, SPEC 6.1) may use `pinia-plugin-persistedstate`, which writes to `localStorage` (`no-restricted-globals`, `no-restricted-properties`, `no-restricted-syntax`).
- **The UI hides what the user cannot do** (`v-permission` on buttons, the route guard on pages), but that is for clarity only. The back end checks every request (`CLAUDE.md`).

## TypeScript and components

- **Strict TypeScript, no `any`.** If `any` is unavoidable (an untyped library), disable the rule on that line with a comment saying why. **Checked** (`@typescript-eslint/no-explicit-any`).
- **API types only from the generated contract**: `ApiSchema<'VehicleDto'>` from `shared/api/types.ts`, which reads `schema.d.ts` generated from `backend/openapi.json` (`npm run api:types`). Never write a DTO type by hand, with one exception:
  - **Temporary types for an endpoint not built yet** (mock first, SPEC 6.3). Its contract is written in SPEC first. Its types are written by hand from that contract in the module's `types.ts`, each under a comment `// Temporary: replace with the generated type when <METHOD> <path> is built (SPEC <section>).` The module's `api/` functions and its MSW handlers use them. The PR that builds the endpoint deletes them and uses the generated types. **Demo v1** (Hugo, 2026-12-10): its features are built against the real API in one PR each, so they have no temporary types.
- **Typed props and emits**: `defineProps<{ ... }>()` and `defineEmits<{ ... }>()`.
- **Split a component when it grows past about 200 lines**: a part with its own state or markup becomes a child component, logic becomes a composable.
- All UI text through vue-i18n keys (`CLAUDE.md`).

## Accessibility (NFR-4)

- **Every input has a label**: Naive UI inputs sit in an `NFormItem` with a `label`; a native input has a `<label>` or `aria-label`.
- **Icon-only buttons have an `aria-label`** (through i18n).
- **The keyboard works**: everything clickable is a button or link (not a `div` with a click handler), the focus order follows the page, and drawers and dialogs can be closed with Escape.
- **Checked** for native elements by `eslint-plugin-vuejs-accessibility` (its recommended rules: labels, `alt` text, valid ARIA, keyboard handlers next to click handlers). It does not see inside Naive UI components; component tests and review cover those.

## Tests

- **Unit tests for every store and composable** (Vitest).
- **Component tests** for the login page, every form (client rules, server field errors, disabled submit while saving) and the `v-permission` directive.
- **An MSW handler for every endpoint** the front end calls, typed with the generated API types (or, for an endpoint not built yet, its temporary types), so mock mode keeps working (`CLAUDE.md`). **Demo v1** (Hugo, 2026-12-10): features are built against the real API and need no handler in `src/mocks` (their component tests still give MSW the answers they need); the existing mock screens, their handlers and the live mock list (below) stay as they are. A test fails on any request without a handler (`src/mocks/tests/unhandled.spec.ts`).
- **Mocked calls on the live site** (SPEC 6.3): calls to built endpoints go to the server; only calls to endpoints not built yet are answered by MSW, except a resource listed whole (below). A page that uses any mocked call shows a banner: sample data, not yet connected to the server, changes are lost on reload.
  - One file lists the endpoints mocked on the live site, by method and path; auth endpoints are never on it, nor are built endpoints, except those of a resource listed whole, and a request not listed goes to the server. When the list is empty, the live build starts no MSW and unregisters the service worker. A test checks that the live build mocks only the listed endpoints.
  - A resource only partly built is listed whole until its task builds every endpoint its contract names (SPEC 6.3), so a page never mixes server data with sample data. The list marks it "not finished" and names what is still to build (endpoints, and fields, filters or sort a contract adds); only its API task, once all of it is built, removes it. A second test reads `backend/openapi.json`, comparing paths by segment with any parameter name matching any other: a listed endpoint is not in it unless its resource is listed whole, and every endpoint in it under a resource listed whole is on the list.
  - Refusals the screens tell apart are read by their problem `type` (`urn:fleetcheck:problem:<code>`, SPEC 7.2) and shown through i18n, never by the server's text.
  - **The mock-only Super Admin** (SPEC 6.3): `superadmin@mock.fleetcheck.test` with the public mock password exists only when `VITE_USE_MOCK=true`, is not listed on the sign-in page, and is never in the live build; a test checks the live build does not contain it.
