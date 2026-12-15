# Changelog

Changes a user or a reader of the code would notice. Dates are the day of the release.

## 1.0.0: Public Edition (2026-12-15)

The first version with a version number. Everything before it was released as it was merged.

### What it can do
- Works out WoF, CoF, registration and road user charges for each New Zealand vehicle, and registration for New South Wales, with the date or distance, the reason and the source.
- A dashboard, a vehicle list and to-dos that follow the records.
- Vehicles, records, odometer readings, maintenance, costs, drivers, their licences, and who drives what.
- Several organisations in one system, kept apart, with their own users and roles. A driver sees only the vehicles assigned to them.
- Receipts and photos, in a local installation only.

### New since the last deployed version
- The product name OdoKoru with its logo. Technical names stay as they were (`docs/phase-1/rename-map.md`).
- A public page that says what the app does and what to try, with no account needed.
- A shared Driver account in the demo.
- The vehicle list shows the kilometres left on road user charges beside the next date, and the vehicle page says which reading they are counted from.
- The notice that the demo is shared stays on every page, error pages included.
- The menu shows only the pages that are built. The planned ones (announcements, usage, vehicle classes, compliance rules, reports, telematics, logs and settings) are left out; their addresses still open a "Coming soon" page.
- A source available licence, with notices for third-party software in the repository and in both images.

### Changed
- An item past its date says "expired on", from the day after the expiry.
- The total on the costs page waits for the entries, and no longer shows $0.00 while it loads.
- The app waits longer for a sleeping demo to wake up, and says that it takes about 30 seconds.
- The sleeping demo wakes sooner: the page and the API start together, the API starts faster, and the page asks again by itself until the API answers.
- The public demo takes no uploads, whatever its settings say.

### Known limits
See "Limits" in [`README.md`](README.md) and "Known issues" in [`docs/iterations.md`](docs/iterations.md).
