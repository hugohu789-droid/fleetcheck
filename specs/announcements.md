# Announcements (later)

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.12 Announcements
Platform-wide notices from the Super Admin, for example a new NZTA rule on warrant of fitness frequency.

- FR-N1 The Super Admin has an Announcements module: create, edit, preview, publish, unpublish and archive announcements.
- FR-N2 Fields: title, summary (one line), body (Markdown, rendered safely), category (from the data dictionary, e.g. Regulation change, System update, Maintenance), importance (normal, important), related jurisdictions (optional, e.g. `NZ`, `AU-NSW`), external link (optional, e.g. the NZTA page), attachments (optional), publish at, expire at, pinned.
- FR-N3 Status: draft, scheduled (publish at is in the future), published, expired, archived. Scheduled and expired states change automatically.
- FR-N4 Audience: all users by default. Optional filters by role and by jurisdiction, so an NSW-only rule change can be shown only to organisations in NSW.
- FR-N5 Every dashboard shows an Announcements card with the **latest three** published announcements: pinned first, then newest. Each line shows the category tag, title and date, with a dot for unread. An important unread announcement is also shown as a one-line banner above the card until it is read.
- FR-N6 Clicking a title opens a dialog with the full announcement (Markdown body, link, attachments). Opening it marks it as read for that user.
- FR-N7 A "View all" link opens an announcement list page with search and category filter, available to every role.
- FR-N8 The header notification bell includes unread announcements.
- FR-N9 Seed data includes one example: the NZ light vehicle inspection changes from 1 November 2026.
- (Later) Org Admins may publish announcements to their own organisation only.
