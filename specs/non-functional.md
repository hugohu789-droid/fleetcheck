# Non-functional requirements

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

## 5. Non-functional requirements

- NFR-1 Responsive: usable on a phone (360 px wide), tablet and desktop. Sidebar collapses to a drawer on small screens; tables switch to card lists on phones.
- NFR-2 Light and dark themes, following the system setting by default, with a switch in the header; the choice is remembered.
- NFR-3 Consistent look across all pages: shared layout, page header, list, form and detail components.
- NFR-4 Accessibility basics: keyboard navigation, labels on form fields, enough colour contrast in both themes.
- NFR-5 Security: tenant isolation as in section 7.1; permission checks on every endpoint; input validation on both sides; no secrets in the repository.
- NFR-6 Code is simple and readable. Complex logic (the compliance engine, date calculations, tenant filtering, menu building) carries comments that explain the reasoning, not just what the line does.
- NFR-7 Every rule has unit tests built from the published rule text, including edge cases.
- NFR-8 **Large fleets**: lists use server-side paging, sorting and filtering. Target: dashboard and vehicle list respond within 2 seconds for an organisation with 10,000 vehicles (seed script provided for load testing). Due items are calculated incrementally, not for the whole fleet on every request.
- NFR-9 **Ready for other countries**: all UI text goes through vue-i18n (English only at first); dates, numbers and currency are formatted by locale; each organisation has a time zone and currency.
- NFR-9a **Dates and times are two different things.**
  - Calendar dates (certificate expiry, first registration, rule effective dates, licence expiry) are stored as `date`, with no time and no time zone.
  - Events (telematics readings, sign-ins, audit entries) are stored as UTC timestamps (`timestamptz`).
  - "Today" for due dates is the current date in the organisation's time zone, worked out once and passed to the engine as the evaluation date. A test covers the hours around midnight in Auckland and Sydney.
- NFR-10 **Mobile**: the web app is a Progressive Web App (installable on a phone home screen, app icon, splash screen, offline page). Field users can add odometer readings and costs from a phone, with a photo of the receipt from the camera.
- NFR-11 The whole stack runs locally with one command (`docker compose up`), and the front end can also run alone against mock data.
