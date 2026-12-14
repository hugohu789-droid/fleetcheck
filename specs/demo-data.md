# Demo data and README (Demo v1)

Part of the product spec (index: `SPEC.md`). Proposed 2026-12-10, for Hugo's review. Task 5.

**Goal.** On the live site, each shared test organisation (FR-A4) has vehicles and records that tell the demo story without any setup, and the README says how to see it.

**Data.** Seeded by the existing demo seeder, in each organisation's tenant scope, only where demo mode is on. Dates are set relative to the organisation's today when the seed runs ("expiry today plus 12 days"), so the statuses read right on the day. The vehicle data of the two shared organisations is seeded again at API start when the last seed is more than 7 days old, so the live site does not drift into "everything overdue". It is also seeded again at once when an organisation holds fewer seeded vehicles or drivers than the current set (an older version of the demo data), and at the next start after a visitor changed its data: added a vehicle, record or reading, edited a vehicle or changed its status, added or changed a driver or an assignment, or marked a to-do done or dismissed (anything written by a signed-in user; the seed and the daily job write with nobody signed in). The live site sleeps when idle and starts again for the next visitor, so the walkthrough's step that adds a record does not spoil the story for the next one, while a visitor's changes last through their own visit (decided 2026-12-12, after the exit check found the overdue van left fixed for a week). A seeded vehicle is one written with nobody signed in. Only organisations holding their demo accounts are reseeded.

- **Kauri Freight** (NZ freight, about 8 vehicles): two heavy diesel trucks (CoF and RUC; one RUC due soon by distance), a diesel ute (all OK), a van whose WoF is overdue (not road legal), a car whose registration is due in about two weeks, an EV first registered after 1 November 2026 with no WoF record (due date from first registration), a vehicle with no registration record (missing data), and one archived vehicle.
- **Harbour Rentals** (NZ rentals and a Sydney branch, about 7 vehicles): light rental cars on CoF A (one due soon), a rental EV with RUC, two `AU-NSW` vehicles (registration, one due soon), and one `off_road` vehicle.
- **Drivers** (`specs/vehicles.md`, "Drivers and assignments"): Kauri Freight has four and Harbour Rentals three, with current and ended assignments. The shared Organisation User of each is linked to one, so signed in as them the "Assigned to me" filter shows a vehicle they can add records to. They are written again with the vehicles.
- **Costs:** Kauri Freight's trucks, ute and van have a few fuel and service entries, so the costs page and its total say something; a Harbour Rentals van and car have one each. Kauri Freight also has a fifth shared account, Jack Driver (role Driver), linked to the driver of KFT202: signed in as them, that is the only vehicle in the list. A demo database from before this account gets it at the next start.
- Each vehicle has a record history of two or three records per obligation and a handful of odometer readings, so the vehicle page shows real history. Plates, makes and models are realistic but invented.

Changes a visitor makes, the walkthrough's own included (step 4's WoF record), stay until the next reseed (Hugo, 2026-12-11, #113), which is now the next start after the visit (Data, above).

**Walkthrough** (the Demo v1 exit check, in the README):
1. Sign in as Kauri Freight's Org Admin. The dashboard shows overdue, due soon and not road legal counts, and the next 30 days.
2. Open the overdue van from the dashboard: the due item says why (rule, date, source).
3. On the Vehicles list, filter by not road legal and by due soon; sort by next due date.
4. Back on the overdue van, add a new WoF record: the item turns OK, the vehicle's status changes and its to-do closes.
5. Sign in as Harbour Rentals' Org Admin: rental cars show CoF instead of WoF, the EV shows RUC by distance, and the Sydney vehicles show registration only.
6. Sign in as Jack Driver: only KFT202 is listed. Add a fuel entry there. Signed in as Kauri Freight's Org Admin again, the entry is on the Costs page and in its total.

**Limits of the public demo.** Anyone can sign in, so the demo holds sample data only. The server keeps these limits; the pages only explain them.
- **Banner.** Every page of a demo shows "Shared demo. Use sample data only. Changes may be reset.", before and after sign-in, and it cannot be closed; before sign-in it adds that other visitors can see what is added. The "not allowed" and "not found" pages, which show no data, leave it out. Before sign-in the pages know from `GET /api/auth/demo-accounts`, after it from `demoMode` of `GET /api/auth/me`.
- **No uploads.** Demo mode switches receipts and photos off whatever `Files:Path` says, except in Development (Docker Compose), where the visitor is the developer.
- **Nothing leaves.** The app has no code that sends e-mail, messages or any other call to another host; a test in `Architecture.Tests` refuses .NET's own mail, HTTP and socket clients in our code. A package that calls out by itself would not be seen by it, so a new package is checked for that. A new user gets a temporary password on the screen, not an invitation.
- **Off means off.** Without `Demo:Enabled` nothing is seeded or written again, the list of accounts answers 404 and no page shows a demo button. Accounts seeded earlier are not removed, and their password is public: never switch demo mode off on a database that had it on and then put real data there. Start real use on a new database.
- **Reset.** Writing the data again touches the two demo organisations only, found by their shared accounts.

**Checking the demo.** `npm run e2e` in `frontend` walks the steps above in a browser on the real app, with no mocks, and checks the main pages at 360, 768 and 1440 px. It changes data, so it runs against localhost only, on a stack in demo mode whose API has just started (a start writes changed demo data again).

**README.** What Demo v1 shows, the live URL, the shared accounts (as the sign-in page lists them), the walkthrough, and how to run it locally.

**Acceptance criteria**
1. A fresh database in demo mode gets this data for both organisations, and running the seeder again within 7 days changes nothing, unless a visitor changed an organisation's data: then that organisation's data is written again.
2. Every status (OK, due soon, overdue, unknown, not road legal) appears in each organisation where its vehicles allow it.
3. The walkthrough works on the live site after deploy.
4. With demo mode on outside Development, a photo cannot be added even where `Files:Path` is set.
5. With demo mode off, the demo accounts are not created and not listed; with it on, writing the demo data again leaves every other organisation as it was.
6. The banner is on the public page, the sign-in page and every page after sign-in that shows data, and on none of them without demo mode.
