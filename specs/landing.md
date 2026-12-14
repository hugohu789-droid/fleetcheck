# Public page and registering interest

Part of the product spec (index: `SPEC.md`). Written 2026-12-14 for Hugo's review.

**Goal.** Someone who has never heard of the product sees what it does, tries the demo, and can say they are interested.

**The page** is `/welcome`, in the same Vue app, open to everyone. The site's own address (`/`) shows it to a visitor who is not signed in; a signed-in user still gets their first page there, and a link to any other page still asks to sign in and then opens that page. When a session ends while someone is working, they get the sign-in page. The page does not wait for the API to wake: a session that takes more than 1.5 seconds to come back shows the page too, with "Open the app" once it is back.

It has: the problem; three things the app does today, each with a picture of the real app on demo data; three steps; how it may be used; questions; the form. "Try the demo" shows only where demo mode is on. It names no price, date, customer or approval, and says that the app does not confirm that a vehicle may be driven. A claim is added only when the app does it.

**Pictures** (`frontend/src/modules/landing/assets`): the dashboard and the overdue van at 1280 x 800, the costs page at 390 x 780, light theme, the menu collapsed so that the product name is not in them, on a local stack with fresh demo data. Take them again when one of these pages changes visibly.

**Registering interest.** Organisation, work email, number of vehicles (a range) and, optional, how they keep track now, with a note on why we ask. "Prepare my message" writes the text in the page and says "Not sent yet". The visitor then opens it in their own e-mail app, addressed to the project's contact address, and presses Send there, or copies it (Hugo, 2026-12-14). The page never says that something was sent, as it cannot know. The answers stay in the page: no API call, browser storage, address of ours or log has them.

The address is `contactEmail` in `frontend/src/shared/brand.ts`. It is public on the page. The page promises two things, which whoever reads that inbox keeps: the message is used only to reply, and it is deleted when its sender asks. Messages must never go into the demo database or GitHub issues. A form that sends by itself would also need a service Hugo has approved and protection against spam.

**Acceptance criteria**
1. A visitor at `/` gets the page, at once, also while the API is asleep; a link to a page inside still leads through sign-in to that page.
2. Without demo mode there is no demo button and no banner.
3. A form with something missing writes no message. A complete one writes exactly what was entered, says it is not sent yet, opens the visitor's e-mail app with it, and makes no call and stores nothing.
4. The page names no price and claims no approval or connection with an agency. Its footer says "source available, not open source" and what is free, and links to the licence, how an organisation asks for permission, and the licences of third parties (Hugo, 2026-12-14).
5. It fits 360, 768 and 1440 px and works from the keyboard.
