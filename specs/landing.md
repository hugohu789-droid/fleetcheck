# Public page

Part of the product spec (index: `SPEC.md`). Written 2026-12-14 for Hugo's review; changed the same day for Public Edition v1.0.0, which has no form for registering interest.

**Goal.** Someone who has never heard of the product sees what it does, who the demo's people are and what to try, and gets into the demo with no account of their own.

**The page** is `/welcome`, in the same Vue app, open to everyone. The site's own address (`/`) shows it to a visitor who is not signed in; a signed-in user still gets their first page there, and a link to any other page still asks to sign in and then opens that page. When a session ends while someone is working, they get the sign-in page. The page does not wait for the API to wake: a session that takes more than 1.5 seconds to come back shows the page too, with "Open the app" once it is back.

It has, in this order: what the product is, with "Try the demo" and the source; a path through the demo with three of its people (a manager, a driver, and a manager of another organisation); the problem; three things the app does today, each with a picture of the real app on demo data; how it may be used; questions. "Try the demo" and the path show only where demo mode is on. It names no price, date, customer or approval, and says that the app does not confirm that a vehicle may be driven. A claim is added only when the app does it.

**Pictures** (`frontend/src/modules/landing/assets`): the dashboard and the overdue van at 1280 x 800, the costs page at 390 x 780, light theme, the menu collapsed so that the product name is not in them, on a local stack with fresh demo data. `npm run pictures` takes them again (`frontend/e2e/pictures.mjs`); do that when one of these pages changes visibly.

**Contact.** The footer has the project's contact address (`contactEmail` in `frontend/src/shared/brand.ts`) as an e-mail link. The page has no form, and sends and keeps nothing.

**Acceptance criteria**
1. A visitor at `/` gets the page, at once, also while the API is asleep; a link to a page inside still leads through sign-in to that page.
2. Without demo mode there is no demo button, no path and no banner.
3. The page names no price and claims no approval or connection with an agency. Its footer says "source available, not open source" and what is free, and links to the licence, how an organisation asks for permission, and the licences of third parties (Hugo, 2026-12-14).
4. It fits 360 to 1920 px and works from the keyboard.
