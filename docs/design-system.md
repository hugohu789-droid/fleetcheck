# Design system

How the app looks: theme, typography, layout, menu and the core screens. It sits next to `docs/frontend.md`, which says how front-end code is written; where the two overlap, `frontend.md` wins. `SPEC.md` decides what is built and when.

Each section says when it applies:

- **Now**: built in the design PRs listed in section 9.
- **With its task**: a reference for a later task in `docs/iterations.md`. Build it as part of that task, not before (`CLAUDE.md`: nothing beyond the task).

The product is named on screen from one file, `frontend/src/shared/brand.ts`, which also holds the tagline, the contact address and the source link; a build can set another name (`docs/phase-1/rename-map.md`); texts use it through vue-i18n, never the name itself. The wordmark is `BrandMark.vue`, a dial drawn for this project in the primary colour, followed by the name; `frontend/public/favicon.svg` is the same dial. Technical names stay `fleetcheck` ([rename map](phase-1/rename-map.md)).

## 1. Direction (now)

The app is used by fleet managers in logistics, construction, trades and rental. Its job is to warn them before a missed date becomes a fine or takes a vehicle off the road. So:

- **Calm surfaces, loud statuses.** Neutral slate and white (light) or charcoal (dark) for everything structural. Strong colour is kept for compliance status, rule conflicts and live vehicle state, so a problem stands out in about a second.
- **Dense on desktop, simple on a phone.** Tables and filters on desktop; cards and full-width drawers on a phone, for people entering an odometer reading in a yard.

## 2. Colour (now)

### 2.1 Where colours live

All colours are defined in one place, `src/app/theme.ts`, as Naive UI `GlobalThemeOverrides` for light and dark, plus a small set of extra tokens that Naive UI has no slot for (status backgrounds now; map markers with their task, I5). Components read them through Naive UI component types (`type="error"`), `useThemeVars()`, or the CSS custom properties the theme sets on the app root. **No hex values, colour names or `rgb()` anywhere else in application code** (`frontend.md`, Statuses and colours); test files may hold them as expected results.

The theme store in `src/app/theme.ts` already follows the system setting until the user picks one, and remembers the pick with `pinia-plugin-persistedstate` (it is on the allow-list in `eslint.config.js`). The overrides are added next to it; the store does not change.

### 2.2 Tokens

| Role | Light | Dark | Used for |
|---|---|---|---|
| Primary | `#0F766E` | `#2DD4BF` | Primary buttons, active menu item, focus ring, links |
| Primary hover | `#115E59` | `#5EEAD4` | Hover on primary elements |
| Primary pressed | `#134E4A` | `#14B8A6` | Pressed state |
| Page background | `#F8FAFC` | `#0B1120` | App background |
| Surface | `#FFFFFF` | `#111827` | Cards, sidebar, tables, drawers, dialogs |
| Surface raised | `#F1F5F9` | `#1E293B` | Table headers, row hover, popovers (dark) |
| Border | `#E2E8F0` | `#1F2937` | Card borders, dividers |
| Text | `#0F172A` | `#F8FAFC` | Headings, values, plates |
| Text secondary | `#475569` | `#94A3B8` | Help text, timestamps, source labels |
| Success | `#15803D` on `#DCFCE7` | `#4ADE80` on `#14532D` | OK, in service |
| Warning | `#B45309` on `#FEF3C7` | `#FBBF24` on `#78350F` | Due soon, idle |
| Error | `#B91C1C` on `#FEE2E2` | `#F87171` on `#450A0A` | Overdue, needs review, not road legal |
| Info | `#0369A1` on `#E0F2FE` | `#38BDF8` on `#082F49` | Announcements, information notes |
| Neutral | Naive UI default tag | Naive UI default tag | Unknown (missing data), archived |
| Map: moving | `#0D9488` | `#2DD4BF` | Live map marker (with its task, I5) |
| Map: idle | `#D97706` | `#FBBF24` | Live map marker (I5) |
| Map: parked | `#64748B` | `#94A3B8` | Live map marker (I5) |
| Map: offline | `#94A3B8` | `#475569` | Live map marker (I5) |

Every text and background pair above meets WCAG AA contrast (4.5:1) for normal text; checked when this file was written (the weakest pairs are light warning 4.51 and light success 4.57). The theme PR adds a unit test that recomputes the ratios of these pairs from `theme.ts`, so a later colour change cannot drop below 4.5. In dark mode, text on a primary button uses the page background colour (`#0B1120`), not white, because white on `#2DD4BF` is too faint.

### 2.3 Statuses

`frontend.md` already fixes the colour of each status; this table adds how each dimension of FR-V9 is drawn. All of it goes through the one `StatusTag` component, which is created by the first task that shows a status (I2), not in the design PRs.

| Dimension (FR-V9) | Values | Look |
|---|---|---|
| Operational | `in_service`, `off_road`, `archived` | Bordered pill with a coloured dot: green, amber, grey |
| Compliance | `ok`, `due_soon`, `overdue`, `unknown` | Soft pill: green, amber, red, grey with a question mark icon |
| Review | `clear`, `needs_review` | `clear` is not shown in lists; `needs_review` is a solid red badge |
| Not road legal (FR-V7) | derived | An extra solid red badge next to the compliance pill |

Rules from SPEC that the look must keep: `needs_review` is red on the vehicle list, the vehicle page, the dashboard and the map marker (FR-C6); switching to `in_service` is disabled with a tooltip saying why when the vehicle is under review or not road legal (FR-V9).

## 3. Typography (now)

- **Fonts**: Inter for the interface, JetBrains Mono for codes. Both are bundled with the app from `@fontsource` packages, not loaded from a font CDN, so the app works offline in mock mode and sends no visitor data to a third party. System fonts are the fallback.
  - UI: `"Inter Variable", Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif` (`@fontsource-variable/inter` registers the family as "Inter Variable")
  - Mono: `"JetBrains Mono", ui-monospace, SFMono-Regular, monospace`
- **Numbers line up**: plates, VINs, odometer readings, engine hours, dates, countdowns, amounts and timestamps use `font-variant-numeric: tabular-nums`, through one shared CSS class (`.num`) defined with the theme.
- **Sizes**: page title 20 px / 600; card title 15 px / 600; body and table cells 14 px / 400; captions, metadata and source badges 12 px / 400.

## 4. Layout (now)

### 4.1 AdminLayout (`src/layouts/AdminLayout.vue`)

- **Sidebar**: 240 px wide, collapsible to 64 px (icons only, label in a tooltip). At the top, the product name and a small context pill: the organisation name for organisation users, "Platform" for the Super Admin. The grouped menu (section 5) scrolls; the collapse button sits at the bottom.
- **Header**, 56 px high:
  - Left: the menu button (below 1024 px only), then a breadcrumb from the current route (group, then page; not shown below 768 px, where the page title is right under it).
  - Right, in this order:
    1. Mode badge: the existing amber "Mock data" tag in mock mode; a quiet "Shared" tag when the signed-in account is a shared account (FR-A4; `isDemo` on the signed-in user until the user management task renames it `isShared`).
    2. Theme menu: Light, Dark, System (the store already supports all three; the current two-way switch is replaced).
    3. Notification bell: **with its task** (to-dos, I4). Not in the design PRs.
    4. User menu: name and role (role code translated through i18n), opening a dropdown with Profile and Sign out. Change password is on the profile page, not in this menu, and is not offered to shared accounts (profile page: FR-A3; shared accounts: FR-A4; **with its task**, I1).
- **Content**: centred, at most 1440 px wide (the live map dashboard may use the full width, I5); padding 24 px on desktop, 12 px on a phone.

The context pill and the demo check need two fields the signed-in user response does not have yet: the organisation name and whether the account is a demo account (now a shared account, FR-A4). They are added to `GET /api/auth/me` in their own small back-end PR before the layout PR (section 9), with tests.

### 4.2 Breakpoints

From `@vueuse/core` `useBreakpoints` with the Tailwind breakpoints, as now; the sidebar threshold moves from `md` (768 px) to `lg` (1024 px).

| Width | Sidebar | Lists (`DataTable`, with its task) | Forms (`FormDrawer`, with its task) | Live map (I5; the list beside the map is FR-D4, I12) |
|---|---|---|---|---|
| 1024 px and up | Fixed, collapsible | Table with a filter bar | Right drawer, 560 px | Map 70%, list 30% |
| 768 to 1023 px | Drawer | Table, scrolls sideways | Right drawer, 80% | Map above list |
| Below 768 px (down to 360 px) | Drawer | Card list | Full width | Full-width map, bottom sheet |

No page may scroll sideways at 360 px (NFR-1).

## 5. Menu (now)

The menu stays in `src/app/menu.ts`, filtered by permission exactly as today; the permission codes and the routes do not change. What changes:

- Each top-level entry gets a `group`; the sidebar renders the groups with Naive UI's `type: 'group'`. A group with no visible entry is left out.
- Each entry gets an `icon` (a component from `lucide-vue-next`, shown through `NIcon`).
- The "Maintenance, costs and usage" submenu becomes three plain entries inside the Fleet group, so there is no nesting inside a group.
- Profile leaves the sidebar and moves to the user menu; its route `/profile` stays.

| Group | Entry | Route (unchanged) | Icon | Super Admin | Org Admin | Org User |
|---|---|---|---|---|---|---|
| Overview | Dashboard | `/` | `LayoutDashboard` | Yes | Yes | Yes |
| Overview | To-dos | `/todos` | `ListChecks` | Yes | Yes | Yes |
| Overview | Announcements | `/announcements` | `Megaphone` | Yes | Yes | Yes |
| Fleet | Vehicles | `/vehicles` | `Truck` | | Yes | Yes |
| Fleet | Drivers | `/drivers` | `IdCard` | | Yes | |
| Fleet | Maintenance | `/maintenance` | `Wrench` | | Yes | Yes |
| Fleet | Costs | `/costs` | `Receipt` | | Yes | Yes |
| Fleet | Usage | `/usage` | `Gauge` | | Yes | Yes |
| Compliance | Vehicle classes | `/classes` | `Layers` | Yes | Yes | Yes |
| Compliance | Compliance rules | `/rules` | `Scale` | Yes | Yes | Yes |
| Compliance | Reports | `/reports` | `ChartColumn` | Yes | Yes | Yes |
| Integrations | Telematics | `/telematics` | `RadioTower` | Yes | Yes | |
| Administration | Organisations | `/tenants` | `Building2` | Yes | | |
| Administration | Users | `/users` | `Users` | Yes | Yes | |
| Administration | Roles | `/roles` | `ShieldCheck` | Yes | Yes | |
| Administration | Subscription | `/subscription` | `CreditCard` | | Yes | |
| Administration | System logs | `/logs` | `ScrollText` | Yes | Yes | |
| Administration | Settings | `/settings` | `Settings` | Yes | Yes | |

Who sees what is unchanged: it follows SPEC 3.3 and the permission codes in `menu.ts`. Resulting groups: Super Admin sees Overview, Compliance, Integrations and Administration; Org Admin sees all five except the Organisations entry; Org User sees Overview, Fleet and Compliance. Labels are the same for every role; what a page shows differs by role. Icon names are checked against the installed `lucide-vue-next` version (names change between versions). The existing menu test is extended to check the groups per role.

## 6. Shared components

Created by the first task that needs them, as `frontend.md` says, following SPEC 6.2:

- **Now** (the design PRs use them): `PageHeader` (title, optional subtitle and an action slot; the breadcrumb is in the header), `EmptyState`, and the existing `ComingSoonPage` restyled with an icon, the feature name and the release it is planned for.
- **With their task**: `StatusTag` and `DataTable` (I2, vehicle list), `FormDrawer` (I2, first form), `PageState` (the first page that loads data), `ChartCard` (I4), `DictSelect` (Release 3, data dictionary).

## 7. Core screens

### 7.1 Sign-in page (now)

`BlankLayout`, `src/modules/auth/pages/LoginPage.vue` and `components/DemoAccountList.vue`:

- From 1024 px: two columns. Left, a brand panel: the product name and three short lines on what it does (i18n). Right, the sign-in form. Below 1024 px: one column, form first.
- Demo accounts (when `GET /api/auth/demo-accounts` returns them): grouped by `organisation` (Kauri Freight, Harbour Rentals), as one-click cards. Only shared accounts are listed: the Super Admin, FleetAdmin, is never listed and has no public password (FR-A4), so there is no "Platform" group. The Org Admin of organisation A stays pre-selected (SPEC 2.2).
- The existing wake-up note stays, as an info alert.

### 7.2 Vehicles (with its task, I2 to I4)

- List: separate filters for operational, compliance and review status, and a one-click "Not road legal" chip.
- Detail header: plate in mono, make, model and year, asset type (vehicle, trailer, plant), jurisdiction (NZ, AU-NSW); on the right, the three statuses and actions behind `v-permission`.
- Rule conflict (FR-C6, I4): a red banner under the header when the vehicle needs review. Org Admins see "Resolve conflict"; Org Users see the notice only. The resolve drawer shows the competing rules or classes side by side, with reasons, due dates and the provisional strictest limits, a choice and a required reason.
- Due items: obligation, status, and separate limits for date, distance and engine hours (never combined, FR-C3a), with the plain-language reason and rule version, or what is missing for `unknown`.
- Data source (FR-G5): a small Telematics, Manual or Import badge and the event time next to odometer and telematics values.

### 7.3 Org Admin dashboard and live map (with its task, I4 and I5)

Top to bottom: needs-review bar in red (when any vehicle needs review, linking to the filtered list); four summary cards (overdue or not road legal, due soon, OK, telematics offline); the live map with Moving, Idle, Parked and Offline counts and the simulator switch, where clicking a marker opens a side panel (a bottom sheet on a phone); then the next 30 days of due items and open to-dos. The announcements card (latest three) joins with announcements in Release 2. Map tiles follow the theme (a light and a dark tile set), as do charts (SPEC 6.3).

## 8. Checks for every design change

- Light and dark both look right; no colour outside `src/app/theme.ts`.
- No sideways scrolling at 360 px; from the layout PR (section 9, item 4), sidebar and drawer switch at 1024 px.
- Every icon-only button has an i18n `aria-label`; all text through i18n (`src/app/locales/en.ts`).
- Unit and component tests updated (menu groups per role, header order, user menu, login grouping); lint, type check and tests pass.
- Screenshots in every front-end PR description: light and dark, at 1440 px and 360 px, of each changed screen (with Playwright from the theme PR, section 9, item 3).

## 9. Delivery plan

Each line is one PR, in this order. New packages approved for this work: `lucide-vue-next`, `@fontsource-variable/inter`, `@fontsource/jetbrains-mono`, and `@playwright/test` as a dev dependency for the screenshots (it was planned for I6).

1. **Rules PR** (Hugo merges): this file as `docs/design-system.md`, linked from `docs/frontend.md` and `CLAUDE.md`; the `md` to `lg` sidebar breakpoint noted in `frontend.md`.
2. **Back end**: `organisationName` (null for the Super Admin) and `isDemo` on `GET /api/auth/me`, with tests and regenerated API types.
3. **Theme and type**: overrides and extra tokens in `src/app/theme.ts`, CSS custom properties, fonts, the `.num` class, contrast test; `@playwright/test` for the PR screenshots.
4. **Layout and menu**: groups and icons in `menu.ts`, collapsible sidebar with the context pill, breakpoint at 1024 px, header in the order above, theme menu, user menu with Profile and Sign out, `PageHeader`, `EmptyState`, restyled `ComingSoonPage`.
5. **Sign-in page**: two-column layout, brand panel, demo accounts grouped by organisation.
