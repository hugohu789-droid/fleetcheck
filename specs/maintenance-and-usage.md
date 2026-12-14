# Maintenance, costs and usage history (later)

Part of the product spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.9 Maintenance, costs and usage history
Org Admins can manage these for all vehicles; Org Users for their assigned vehicles, through the driver linked to them (3.4; they can edit and delete only their own entries, within 7 days).

- FR-M1 **Maintenance records**: date, odometer, type (from the data dictionary: scheduled service, repair, tyres, battery, inspection), description, workshop, parts, labour, cost, next service due by date and/or km, attachments (invoice, photos).
- FR-M2 **Service schedules**: each vehicle can have a service interval (e.g. every 10,000 km or 12 months, whichever comes first). The next service is a due item like any compliance obligation, so it appears in to-dos and dashboards.
- FR-M3 **Costs**: date, category (fuel, charging, road user charges, tolls, parking, insurance, registration, repairs, other), amount, GST, supplier, payment method, receipt attachment, optional fuel litres or kWh and odometer. Maintenance costs are linked to their maintenance record, not entered twice.
- FR-M4 **Usage history**: who used the vehicle and when: driver (FR-V4), start and end time, start and end odometer, purpose (business, private, travel to work), notes. Entered by hand or created from telematics trips.
- FR-M5 Cost reports on the dashboard: cost per vehicle, per category and per month; cost per km where odometer data allows.

## Vehicle log (approved by Hugo, 2026-12-13)

What people do to and spend on a vehicle, who wrote it down, and the papers that prove it. Three tasks, one PR each. Where this part differs from 4.9 above or from `specs/vehicles.md`, this part wins.

**Not in these tasks:** repeating service schedules ("every 10,000 km or 12 months", FR-M2; a reminder for the next service typed in is in task 2), usage history (FR-M4), cost reports (FR-M5), fault reports by a driver, accidents, fines, and following a repayment until it is paid.

**Decided by Hugo, 2026-12-13:** failed inspections are recorded; "paid personally" is only a mark; receipts are optional; files can be uploaded only in the local deployment, since the live demo has no file storage (Azure charges for it).

### Task 1: who added it, returning a vehicle, fuller compliance records

**Who added it.** Every compliance record and odometer reading on the vehicle page names who added it: `addedBy` (`{ id, displayName }` or null), read from the stored `created_by`, so older ones show it too. Null (demo data, an import) is shown as "System". Anyone who sees the vehicle sees the name, and nothing else about the person. Beside the name is when it was entered, to the second, in the organisation's time zone: a record's and a log entry's `addedAt`, from the stored `created_at`, and a reading's `recordedAt` (Hugo, 2026-12-14). The dates of a record or an entry stay calendar dates.

**Returning a vehicle.** The driver linked to the signed-in user may end their own current assignment.

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `POST /api/vehicle-assignments/{id}/return` | `vehicle:return` | `readingKm` (optional) | 204 |

- It ends the assignment today, at once, with no approval. The optional last reading is added in the same transaction, under the rule of FR-V3a: a lower one is 400 on `readingKm`, and nothing ends.
- The vehicle's response gives the user's own assignment, `myAssignmentId`, or null: a driver may not read the history. After returning, the page goes back to the list, since a driver no longer sees the vehicle.
- Only an assignment of the driver linked to the user; any other is 404. One already ended is 409. It takes the vehicle's row lock first, as ending does.
- A driver cannot assign a vehicle to themselves, the one just returned included: that needs `vehicle:assign`. The button asks for confirmation and says so to whoever lacks it.
- **The assignment history names both people:** who assigned the vehicle (`assignedBy`) and who ended or returned it (`endedBy`, null while current), each `{ id, displayName }` or null ("System"), beside the driver and the two dates, and when they did it, to the second: `assignedAt` and `endedAt` (null while current; Hugo, 2026-12-14). The start and end dates can be earlier days, entered afterwards, so they stay dates of their own. All are read from what is already stored, so older assignments show them too. Ended by archiving the vehicle or the driver, it names whoever archived it. The vehicle page and the driver page show both; the history still needs `driver:read`, so a Driver user does not see it.
- **`vehicle:return`** is a new permission (Vehicles menu, needs `vehicle:read`), so an organisation can switch it off. The templates Organisation Admin, Organisation User and Driver get it. A migration gives it to the organisations' copies of those three, found by their link to the template, and is safe to run twice. A role or template without `vehicle:read` does not get it, since it needs that one. It changes data, so Hugo merges that PR.

**Fuller compliance records.** New fields, all optional but `result`:
- `result`: `passed` (the default, and what every existing record gets) or `failed`. Only `wof` and `cof` can be failed. A failed record has `failureReason` (required, at most 1000 characters) and no expiry date, and is dated today or earlier (400 on `issuedOn`; Hugo, 2026-12-14): otherwise no real pass could close its to-do until that day.
- `placeName` (at most 100) and `placeAddress` (at most 200): who did the inspection, and where.
- `odometerKm`: the reading on the paper. With an `issuedOn` of today it is also added as a reading, under the rule of FR-V3a; with an earlier date it stays on the record only.

**A failed inspection** is never the "latest record" of `specs/compliance-engine.md`: it changes no due item, due date or status, since the earlier record's printed expiry still stands as printed (FR-C4a). The app says nothing about whether the vehicle may be driven meanwhile; a rule about that needs a cited source first.
- It makes one open to-do of high priority, source `failed_inspection`: "WoF failed on 12 December 2026 for ABC123". Another failure of the same obligation updates that to-do. It stands beside the due item's own to-do, if there is one: that one says the certificate runs out, this one that the vehicle needs fixing.
- A passed record for the same obligation, issued on or after that day, closes it. Closed by hand, it stays closed until a failure is entered after that, also one of the same day or an earlier one. Archiving the vehicle dismisses it.

**Acceptance criteria**
1. A record and a reading show the name of whoever added them, also those from before this task; a seeded one shows "System".
2. A driver returns their own vehicle, with and without a last reading; their next request no longer finds the vehicle, and the history names who assigned it and, as the one who ended it, the driver's user. Another driver's assignment is 404, an ended one 409, a lower reading 400 with the assignment still open.
3. Without `vehicle:return` the button is not shown and the API answers 403. The migration gives it to the three roles in an existing organisation, adds nothing on a second run, and leaves the organisation's own roles alone.
4. A failed WoF leaves the due item and the compliance status as they were and opens one to-do; a later pass closes it.
5. A failed registration or RUC record, a failed record with an expiry date or without a reason, and a passed one with a failure reason are 400 on the field.
6. Another organisation's assignment is 404 and stays unchanged (cross-tenant test).

### Task 2: log entries and costs

One button on the vehicle page, **Add entry**. The type is chosen first and decides the fields.

| Type | Menu | Own fields | Amount |
|---|---|---|---|
| `fuel` | Costs | `litres` (required), `isFullTank` | required |
| `charging` | Costs | `kwh` (required), `chargingPlace` (`home`, `work`, `public`) | required; 0 is allowed |
| `service`, `repair`, `tyres` | Maintenance | `description` (required), `nextServiceDate`, `nextServiceKm` (`service` only) | optional (warranty work) |
| `tolls`, `parking`, `insurance`, `cleaning` | Costs | none | required |
| `other` | Costs | `title` (required, at most 100): what it was | optional |
| `compliance` | Costs | the compliance record it belongs to | required |

- **Every entry:** date (today or earlier), `supplier` (at most 100), `odometerKm`, `paymentMethod` (`company`, `personal`), notes (at most 1000), and who added it. `personal` is only a mark.
- **Money:** `amount` is what was paid, GST included, in the organisation's currency. `gstAmount` is optional, typed from the receipt and never calculated; it cannot be above the amount.
- **Reading:** an entry dated today with `odometerKm` also adds an odometer reading, under the rule of FR-V3a. With an earlier date it stays on the entry only.
- **One cost, one entry.** The compliance record form has an optional amount, GST and payment method. Filled in, they make a `compliance` entry linked to the record in the same transaction, with the record's issue date as its date and its place as the supplier. That type cannot be added by hand, and the record shows its amount from the entry. Sending an amount without `cost:write` is 403.
- **A record's cost added later** (Hugo, 2026-12-14). A record with no cost, because none was given or it was removed, offers **Add cost** on the vehicle page: amount, GST and payment method; date, place and reading are the record's. It makes the `compliance` entry of the record and adds no odometer reading. Who may: as adding an entry, with `cost:write`. The API says with each record whether the caller may (`canAddCost`). A record that has a cost is 409, also when the caller may not see that cost; one issued in the future is 400 on `amount`.
- **Next service reminder.** The vehicle's latest `service` entry (by date) that is not removed, and has a next date, a next reading or both, gives one to-do, source `service`: "Service due 5 March 2027 for ABC123", or "Service due at 120,000 km for ABC123".
  - It opens 30 days before the date, or 1,000 km before the reading, whichever comes first: the same limits as `specs/compliance-engine.md`. Each limit is checked on its own; a date is never compared with a distance. Priority is `normal`, and `high` once a limit is passed.
  - It is worked out with the due items, on every entry or reading and in the daily job, by a pure function. It is not an obligation: it never changes the compliance status or "not road legal".
  - A newer `service` entry closes it as done, and starts the next reminder if it has a next date or reading. Closed by hand, it stays closed for those limits. An archived vehicle gets none.
  - The vehicle page shows the next service date and reading.

**Who sees and changes what**
- Types under Maintenance need `maintenance:read` and `maintenance:write`; the others `cost:read` and `cost:write`.
- A user whose roles are all of vehicle scope `assigned` sees only the entries they added themselves, on vehicles now assigned to them; any other is 404. That includes the amount on a compliance record. Everyone else sees every entry of the vehicles they can see.
- Adding follows the rule for records: with `vehicle:write` on any visible vehicle, without it only on one assigned to their driver (403 otherwise).
- Changing or removing: with `vehicle:write` any visible entry; without it only one's own, within 7 days of adding it, while the vehicle is assigned to them (403 after that). The type and the vehicle cannot be changed.
- **Removing** keeps the row, with the status `removed`: business data is not deleted (`docs/database.md`). A removed entry is in no list or total. A reading it added stays.
- The Driver template gets `cost:read`, `cost:write`, `maintenance:read` and `maintenance:write`. A migration gives them to the organisations' copies, as in task 1; Hugo merges that PR.

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `GET /api/log-entries` | by type, above | `vehicleId`, `type`, `menu` (`costs`, `maintenance`), `from`, `to`, `paymentMethod`, `page`, `pageSize`, `sort` (`date`, `amount`; default `-date`) | List of entries, and `totalAmount` of everything the filters match |
| `POST /api/log-entries` | by type | `vehicleId`, `type` and its fields | 201: Entry |
| `PUT /api/log-entries/{id}` | by type | the fields, `rowVersion` | Entry |
| `POST /api/log-entries/{id}/remove` | by type | `rowVersion` | 204 |
| `POST /api/vehicles/{id}/records/{recordId}/cost` | `cost:write` | `amount`, `gstAmount`, `paymentMethod` | 201: Vehicle |

- **Screens:** a Log card on the vehicle page; the Costs and Maintenance pages (the existing menu entries) list the entries of every visible vehicle, with filters and the total. Costs also lists Maintenance entries that have an amount, for a user who may read both. At 360 px the form is one column with number keyboards, since drivers fill it in at the pump.

**Details settled while building it**
- Every endpoint also needs `vehicle:read`, since an entry is of a vehicle. Asking for a `menu` or `type` whose entries one may not read is 403; changing such an entry is 404.
- Changing an entry never adds or changes an odometer reading; a wrong reading is corrected as any other. A `compliance` entry keeps its record's date (400 on `date`), and a record with an amount is dated today or earlier (400 on `issuedOn`).
- "Within 7 days" is 7 times 24 hours from when it was added. The API says with each entry whether the caller may change it (`canChange`).
- The next service date and reading are shown to everyone who sees the vehicle, whoever added the service: the to-do says them too.
- An entry keeps the currency the organisation had when it was added. `totalAmount` adds up the entries in the organisation's currency now.
- With both limits near, the to-do's title names the one that has passed, or else the date. Removing the latest `service` entry makes the one before it the latest again; with none left the to-do is dismissed.
- The migration gives the four permissions only to a Driver copy that still has `vehicle:read`. Undoing the migration leaves them in place.

**Acceptance criteria**
1. Each type saves with its own fields; a field of another type, and a missing required one, are 400 on that field.
2. An entry dated today with a reading above the latest adds the reading; a lower one is 400 and nothing is saved.
3. A WoF record with an amount makes one entry, counted once in the total.
4. A Driver user sees their own entries only, also in the total; a colleague's entry on the same vehicle is 404. A Fleet Manager sees both.
5. A driver changes their own entry on day 7 and gets 403 on day 8, or once the vehicle is returned (404, as for any vehicle they no longer see).
6. A next service 30 days away, or 1,000 km away, opens one to-do; 31 days and 1,001 km away open none; recalculating makes no second one. A newer service closes it. The compliance status stays as it was throughout.
7. A removed entry leaves the lists and the total, and stays in the database and the audit log.
8. Another organisation's entry or vehicle is 404 on every endpoint and unchanged (cross-tenant tests).
9. A record's removed cost is added again to the same record and counted once. A second cost is 409, also of two added at once; without `cost:write`, or on a vehicle not assigned to someone without `vehicle:write`, it is 403; another organisation's record is 404.

### Task 3: receipts and photos, local deployment only

**Where files are kept.** In a folder on the API's own disk: a Docker volume in `compose.yaml`. No file server, no new container, no new package. The API reaches it through one interface, `IFileStore`, so cloud storage can replace the folder later without touching the feature.

- **On or off:** the setting `Files__Path`. `compose.yaml` sets it; the live deployment does not, and nothing changes in `infra/`. With no path, uploads are off.
- **When off:** uploading and downloading answer 404 with the problem type `files-disabled`. `GET /api/auth/me` gives `filesEnabled`, so the pages show no upload button, only "Receipts can be added in the local version". Nothing else about an entry or a record changes.
- It also keeps the live demo safe: its passwords are public, so anyone could otherwise store files there.

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `POST /api/log-entries/{id}/files`, `POST /api/compliance-records/{id}/files` | as for changing the entry, or adding the record | one file (multipart) | 201: File |
| `GET /api/files/{id}` | as for seeing its entry or record | | The file |
| `POST /api/files/{id}/remove` | as for adding one | | 204. The row is marked `removed`; the file stays on disk, like the rest of what is removed |

- **`attachment`** (tenant-owned): its log entry or its compliance record (exactly one), the file name, type, size, who added it, and the status `active` or `removed`. An entry and a record list their files: `id`, `fileName`, `contentType`, `size`.
- **Allowed:** pictures only, JPEG and PNG (Hugo, 2026-12-13); a PDF is refused. Checked by the file's first bytes and not only its name; at most the organisation's size limit each (below), and 5 for each entry or record. Anything else is 400 on `file`, with the reason. The phone's camera can be used directly.
- **Photos are made smaller before they are sent:** the page scales a photo to at most 2,000 pixels on its long side and saves it as JPEG, with the browser's own canvas (no library). If it is still over the limit, the page saves it again at a lower quality, and says so if it cannot get it under. The place and time stored inside the photo are dropped.
- **Size limit for each organisation** (Hugo, 2026-12-13): `maxFileSizeMb`, a whole number from 1 to 10, 1 for every organisation until it is changed.
  - Only the Super Admin sets it, on the organisation's page under Settings (`tenant:manage`), through the existing edit of an organisation and its row version; a request without it leaves it as it is. An Org Admin can neither see nor change the setting; the upload form names the limit to whoever uploads.
  - The API checks the size of what arrives against the organisation's own limit, read from the database on each upload, so a change counts at once. Files already stored stay when the limit goes down.
  - `GET /api/auth/me` gives `maxFileSizeMb` beside `filesEnabled`, so the page can check before it sends. Where files are off, the setting is not shown.
  - 10 MB is the most the server itself accepts, whatever is set. The change is in the platform audit log, like any other edit of an organisation.
- **Safety:** the path on disk is the organisation's ID and the file's own ID, never the name from the request. A file is sent only through the API after the same checks as its entry or record, with `nosniff`; there are no public links, which replaces the short-lived links of section 7.1 here.
- **Who may open it:** on a compliance record, everyone who sees the vehicle, so the form says not to add a photo that shows a price they should not see. On an entry, whoever sees the entry.
- **Order of writing:** the file first, then the row. If the row fails the file is deleted again. A file whose row is there but which is missing on disk is 404, and logged.
- **Optional:** with files on, the lists mark an entry that has an amount and no file "No receipt". With files off, they do not.
- **Deployment:** Nginx accepts 1 MB by default, so the limit is raised for the upload paths only: to 11 MB (the 10 MB above, and the form around the file) on a local stack, and to 1,300 KB on the live site, for pictures of at most 1 MB once uploads are switched on there (Hugo, 2026-12-14; `UPLOAD_LIMIT`); the public demo takes none. An organisation's limit above 1 MB has no effect there until that is raised too; the API image runs without root, so the folder is made in the image with the right owner. `compose.yaml`, the Dockerfile and Nginx change, so Hugo merges that PR.
- **Keeping them:** the files live in the Docker volume `files`. `docker compose down` keeps it; `docker compose down -v` deletes it together with the database. The README says so.
- The demo reseed deletes the files of the two shared test organisations with their entries.

**Acceptance criteria**
1. Locally, a JPEG and a PNG are added to an entry and to a record, opened again after a restart, and removed.
2. With no `Files__Path`, the upload button is not shown and the endpoints answer 404 `files-disabled`; adding entries and records works as before.
3. A PDF, a program renamed to `.jpg`, a file over the organisation's limit and a sixth file are 400 with a clear message, and nothing is left on disk.
4. A large photo from a phone arrives at 2,000 pixels or less, without its location. A driver cannot open the file of a colleague's entry (404).
5. Another organisation's file cannot be opened, removed or added to (cross-tenant tests); a name such as `../../x` changes nothing about where the file is stored.
6. The Super Admin raises one organisation's limit from 1 to 3 MB: a 2 MB picture sent to the API is then accepted there, and still refused in another organisation. 0, 11 and 1.5 are 400 on `maxFileSizeMb`. An Org Admin gets 403 on the endpoint.
7. After the deploy, the live site shows no upload button and no size setting.
