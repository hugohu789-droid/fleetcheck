# Vehicles and drivers

Part of the OdoKoru spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.5 Vehicles and drivers
- FR-V0 **Asset types**: every asset is a `vehicle` (road vehicle), `trailer` or `plant` (non-road equipment such as excavators, forklifts, generators). Plant is tracked mainly by engine hours rather than kilometres; its obligations (servicing, equipment certificates) can be hours-based or date-based. The asset type decides which fields and rules apply.
- FR-V1 Create, edit, archive vehicles: plate, VIN, make, model, year, jurisdiction, organisation vehicle class, use (private, rental, commercial), GVM, fuel type, first registered in NZ, first registered anywhere, photo (optional), extra attributes defined by the class (stored as JSON, see section 8.4). Who drives a vehicle is not a field on it: it comes only from its assignments to drivers (FR-V4, FR-U3).
- FR-V2 Record compliance records: obligation, date met, expiry date or end odometer, certificate number, notes, attachment (optional).
- FR-V3 Record odometer readings by hand, or receive them automatically from telematics (see 4.10). Each value records its source.
- FR-V3a **Odometer model.** Three things are kept apart:
  - the **meter reading** shown on the dashboard of the vehicle (`odometer_reading`);
  - the **distance used** for RUC, service intervals and cost per km, which only ever increases;
  - **meter change events** (meter replaced or corrected: last reading of the old meter, first reading of the new one, date, reason).
  In the demo release meter changes are not supported. A reading lower than the last one is rejected, logged, and creates a to-do saying the case needs manual handling. Meter change events come later (see section 2).
- FR-V4 Drivers: name, linked user (optional), status; and later licence number, licence class, licence expiry (a licence expiry is also an obligation and produces due items).
  - **A driver is a person; a user is a login** (Hugo, 2026-12-12). They are separate records. Many drivers never sign in; they still get assignments, and later licence checks. A driver without a login does not count toward the user limit (FR-T2).
  - **Driver** (`driver`, tenant-owned): `name` (required), `user_id` (null, or a user of the same organisation, loaded through the tenant filter; unique within the organisation, so a user is linked to at most one driver), `status` (`active`, `archived`).
  - **Vehicle assignment** (`vehicle_assignment`, tenant-owned): vehicle, driver, start date, end date (null while current). A vehicle can have more than one current driver, for example for shifts. The history is kept; nothing is deleted.
  - **Assigning** needs `vehicle:assign` (3.4): creating and ending assignments, from the vehicle page or the driver page. **Linking** a driver to a user, and unlinking them, needs `user:write` as well as `driver:write`, because a link gives the user access to vehicles.
  - **Start date:** today or earlier (to record history), never in the future. The same driver and vehicle cannot have two open assignments at once (409). Ended ones may overlap each other and the open one (Hugo, 2026-12-14): the history is what people entered, and nothing is counted from it.
  - **End date:** today unless another date is given; not before the start date, and not in the future. An assignment is current while it has no end date, so ending it takes effect at once, whatever the date. "Today" is in the organisation's time zone.
  - **Archiving a driver** ends their open assignments on that date. An archived driver cannot get a new assignment. The link to their user stays, but gives no vehicles; it still counts as that user's one link, so linking the user to another driver means unlinking this one first. Restoring a driver does not restore their old assignments.
  - **Archiving a vehicle** ends its open assignments on that date. An archived vehicle cannot be assigned.
  - **Disabling a user** changes neither the driver nor the assignments: the person may still drive.
  - **Driver names:** anyone who can see a vehicle sees the names of its assigned drivers, and nothing else about them. The driver list and the driver page need `driver:read`.
  - Task 5 (`docs/iterations.md`) builds the name, the linked user, the status and the assignments. The licence fields come later.
- FR-V5 The vehicle list respects subscription limits (maximum vehicles).
- FR-V6 **Bulk import** of vehicles and drivers from CSV, so a large fleet can be set up quickly: download a template, upload, preview with row-level validation errors, then confirm. Imported values record their source as `import`.
- FR-V9 **Vehicle status has three separate dimensions**, because a vehicle can be in the workshop, have a rule conflict and an expired WoF at the same time, and one status value would lose information.

  | Dimension | Values | Set by |
  |---|---|---|
  | Operational status | `in_service`, `off_road`, `archived` | Org Admin |
  | Compliance status | `ok`, `due_soon`, `overdue`, `unknown` (missing data) | Calculated from due items: the worst one wins |
  | Review status | `clear`, `needs_review` | Calculated by the engine (FR-C6); cleared only by an Org Admin decision |

  - **The blocked action is returning a vehicle to service.** A vehicle cannot be moved to `in_service` (including when it is created) while its review status is `needs_review` or a critical obligation is overdue (FR-V7). The back end rejects the change with a validation error; the front end disables the option and says why.
  - If a conflict or an overdue item appears on a vehicle that is already in service, the system does not take it off the road by itself, because that is the customer's operational decision. It shows the vehicle in red and creates a high-priority to-do.
  - Lists and the map can filter on each dimension separately.
- FR-V7 **Not road legal** is derived, not stored: a vehicle is not road legal when a critical obligation (registration, WoF, CoF) is overdue. It shows in red on lists, the vehicle page and the map, and a high-priority to-do is created.
- FR-V8 **Driver and vehicle check**: each vehicle class has the licence classes allowed to drive it. The check uses the vehicle's assigned drivers (FR-V4). Assigning a driver whose licence class does not cover the vehicle, or whose licence has expired, shows a warning and creates a to-do.

#### Vehicles, read (FR-V0, FR-V1, FR-V7, FR-V9, FR-C2, FR-C3, FR-C3a; `vehicle:read`)

| Method and path | Request | Response |
|---|---|---|
| `GET /api/vehicles` | `page`, `pageSize`, `search` (plate, make or model), `assetType`, `operationalStatus`, `complianceStatus`, `reviewStatus`, `notRoadLegal` (`true`), `assignedToMe` (`true`), `sort` (`plate`, `nextDueDate`, `complianceStatus`; default `plate`) | List of vehicle summaries |
| `GET /api/vehicles/{id}` | | Vehicle |

- **Vehicle summary:** `id`, `plate`, `assetType` (`vehicle`, `trailer`, `plant`), `make`, `model`, `year`, `jurisdictionCode`, `className`, `operationalStatus` (`in_service`, `off_road`, `archived`), `complianceStatus` (`ok`, `due_soon`, `overdue`, `unknown`), `reviewStatus` (`clear`, `needs_review`), `notRoadLegal` (FR-V7, worked out by the server), `nextDue` (the due item that falls due first: `obligationName`, `status`, `dueDate`, `dueOdometerKm`; or null), `nextDueDistance` (list only: the due item with the lowest end reading: `obligationName`, `status`, `dueOdometerKm`, `kmLeft` from the latest reading, negative when past it and null with none; or null. The list shows it under the next due date, as neither says which comes first, FR-C3a; Hugo, 2026-12-14), `assignedDrivers` (`[{ id, name }]`, the drivers currently assigned; shown to everyone who can see the vehicle, FR-V4), `assignedToMe` (true when one of them is the driver linked to the signed-in user, 3.4).
- **Vehicle:** the summary's fields, and `vin`, `use` (`private`, `rental`, `commercial`), `gvmKg`, `fuelType`, `firstRegisteredNz`, `firstRegisteredAnywhere`, `odometer` (`{ readingKm, source, recordedAt }` or null; `source` is `manual`, `telematics` or `import`, FR-G5), `extraAttributes` (an object, 8.4), `dueItems`, `rowVersion`.
- **Due item:** `id`, `obligationCode`, `obligationName`, `status` (`overdue`, `due_soon`, `ok`, `not_applicable`, `missing_data`), `dueDate`, `dueOdometerKm`, `dueEngineHours` (each null when the item has no such limit; never combined, FR-C3a), `reason` (plain language), `missingFact` (the fact to enter, for `missing_data`; otherwise null), `rule` (`{ code, version, sourceUrl, sourceCheckedOn }`), `provisional` (true while the vehicle needs review, FR-C6).
- `nextDueDate` sorts by the summary's `nextDue.dueDate`, with vehicles that have none last.
- An Org User reads every vehicle of the organisation; only the vehicles assigned to them, through the driver linked to them (3.4), take their records (3.3; Hugo, 2026-12-09). `assignedToMe` tells the screen which. A user whose roles are all of vehicle scope `assigned` reads only those vehicles; any other is 404 (3.4).

### 8.4 Extra vehicle attributes
Different classes need different fields (seats for a bus, lift capacity for a forklift). Each vehicle class stores a small JSON schema for its extra attributes; `vehicle.extra_attributes` (`jsonb`) is validated against it on the back end, and the front end renders the extra fields from the same schema. This avoids an entity-attribute-value table and keeps queries simple.

## Demo v1

Proposed 2026-12-10, for Hugo's review. Where this part differs from the text above, this part wins for Demo v1.

**Scope.** Road vehicles only (`assetType` is always `vehicle`). After Demo v1: trailers and plant, drivers and their assignments, vehicle classes (without assignments an Org User's "my vehicles" is empty for now), photos, extra attributes, bulk import, editing or deleting a record. Review status is always `clear` (rule conflicts, FR-C6, come later), so it is not shown.

**Data** (tenant-owned, `docs/database.md`):
- `vehicle`: `plate` (1 to 10 characters, stored upper-case, unique in the organisation without case), `vin` (null or 17 characters), `make` and `model` (each 1 to 50), `year` (1900 to next year), `jurisdiction_code` (`NZ`, `AU-NSW`), `use` (`private`, `rental`, `commercial`), `gvm_kg` (1 to 100,000), `fuel_type` (`petrol`, `diesel`, `electric`, `hybrid`, `other`), `first_registered_nz` and `first_registered_anywhere` (each a date or null), `operational_status` (`in_service`, `off_road`, `archived`).
- `compliance_record`: `vehicle_id`, `obligation_code` (`wof`, `cof`, `rego`, `ruc`), `issued_on` (date), `expiry_date` (date; required for `wof`, `cof`, `rego`, on or after `issued_on`; null for `ruc`), `end_odometer_km` (required for `ruc` only), `certificate_number` (null or at most 50), `notes` (null or at most 1000). Records are only added in Demo v1; a wrong one is corrected by adding a newer one. For each obligation the record with the latest `issued_on` counts.
- `odometer_reading`: `vehicle_id`, `reading_km` (0 to 2,000,000), `recorded_at` (UTC event time, set by the server), `source` (`manual`, `import`). A reading lower than the latest is refused (FR-V3a); the to-do for that case comes after Demo v1.

### Part 1: list and detail (task 1)

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `GET /api/vehicles` | `vehicle:read` | `page`, `pageSize`, `search` (plate, make or model), `operationalStatus`, `complianceStatus`, `notRoadLegal` (`true`), `sort` (`plate`, `nextDueDate`, `complianceStatus`; default `plate`) | List of vehicle summaries |
| `GET /api/vehicles/{id}` | `vehicle:read` | | Vehicle |

- **Summary:** `id`, `plate`, `make`, `model`, `year`, `jurisdictionCode`, `operationalStatus`, `complianceStatus`, `notRoadLegal`, `nextDue` (as 7.2 above, or null). Archived vehicles are left out unless `operationalStatus=archived` is asked for.
- **Vehicle:** the summary's fields, and `vin`, `use`, `gvmKg`, `fuelType`, `firstRegisteredNz`, `firstRegisteredAnywhere`, `odometer` (latest reading or null), `dueItems` (7.2 above), `records` (newest `issuedOn` first), `odometerReadings` (newest first, at most 20), `rowVersion`.
- Until task 3 builds the engine, `complianceStatus` is `unknown`, `nextDue` null, `notRoadLegal` false and `dueItems` empty.
- **Screens:** the Vehicles page (the existing menu entry): `DataTable` with search, filters, sort and status tags, each plate a link. The vehicle page: plate, make, model and year in the header with the status tags; cards for due items (first), details, compliance records (history) and odometer readings. A due item counted in distance says how much is left and from which day's reading; when that reading is more than 30 days old it says so and offers to add one (30 days is our own choice, not a rule). An item that is overdue, due soon or missing data has a button that opens the form for what it needs. The card says that reminders come from the records entered and do not confirm that a vehicle may be driven.
- A few vehicles are seeded in each shared test organisation so the pages show data; the full set comes with task 5.

**Acceptance criteria**
1. The Org Admin of Kauri Freight sees only Kauri Freight's vehicles; a Harbour Rentals vehicle's ID gets 404 (cross-tenant test).
2. Search, each filter, each sort and paging work as listed; another `sort` gets 400 on `sort`.
3. Archived vehicles are hidden unless asked for.
4. The vehicle page shows the details, the records newest first and the readings.
5. An Org User reads the list and a vehicle; a platform user gets 403.
6. Both pages work at 360 px, in light and dark.

### Part 2: create, edit, records, readings and status (task 2)

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `POST /api/vehicles` | `vehicle:write` | the vehicle's fields; `operationalStatus` `in_service` or `off_road` | 201: Vehicle |
| `PUT /api/vehicles/{id}` | `vehicle:write` | the vehicle's fields except `operationalStatus`, and `rowVersion` | Vehicle |
| `POST /api/vehicles/{id}/status` | `vehicle:write` | `operationalStatus`, `rowVersion` | Vehicle |
| `POST /api/vehicles/{id}/records` | `vehicle_record:write` and `vehicle:write` (Demo v1) | `obligationCode`, `issuedOn`, `expiryDate`, `endOdometerKm`, `certificateNumber`, `notes` | 201: Vehicle |
| `POST /api/vehicles/{id}/odometer-readings` | `vehicle_record:write` and `vehicle:write` (Demo v1) | `readingKm` | 201: Vehicle |

- Text is trimmed; a blank optional field is null. A plate already used in the organisation gets 400 on `plate` (another organisation may use it). A stale `rowVersion` gets 409 `row-changed`.
- Moving a vehicle to `in_service` is refused with 400 on `operationalStatus` while it is not road legal (FR-V7, FR-V9), enforced in Domain; it takes effect once task 3 calculates due items.
- In Demo v1 only the Org Admin writes. An Org User gets 403 on every write, since records are taken only for assigned vehicles (3.3) and assignments come later. Replaced for records and readings by "Drivers and assignments" below.
- **Screens:** "Add vehicle" on the Vehicles page and "Edit" on the vehicle page open a `FormDrawer`; "Add record" and "Add reading" on the vehicle page open drawers; the operational status is changed from the vehicle page, with the in-service option disabled and the reason shown while the vehicle is not road legal.

**Acceptance criteria**
1. Create and edit check every rule above, and server field errors show under their inputs.
2. With Kauri Freight's token, a Harbour Rentals vehicle's ID with its real `rowVersion` gets 404 on edit, status, record and reading, and the vehicle is unchanged (cross-tenant tests).
3. A stale `rowVersion` gets 409; a lower reading gets 400 on `readingKm`; a duplicate plate gets 400 on `plate`.
4. An Org User gets 403 on each write.
5. A new record or reading shows at the top of the vehicle page's history.

## Drivers and assignments (task 5, part 1; FR-V4, FR-U3)

Approved by Hugo, 2026-12-13. The rules are FR-V4 above; this part adds the API, the screens and the acceptance criteria. Vehicle scope and the Driver role are part 2 (`specs/roles-and-permissions.md`, 3.6).

**Data** (tenant-owned; one migration that only adds tables)
- `driver`: `name` (1 to 100 characters, not unique: two people can share a name), `user_id` (null or a user of the same organisation; unique in the organisation), `status` (`active`, `archived`).
- `vehicle_assignment`: `vehicle_id`, `driver_id`, `start_date`, `end_date` (null while current; on or after `start_date`). A partial unique index allows one open assignment per vehicle and driver.
- Composite foreign keys with `tenant_id`, so a row cannot point at another organisation's vehicle, driver or user.

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `GET /api/drivers` | `driver:read` | `page`, `pageSize`, `search` (name), `status` (default `active`), `sort` (`name`) | List of drivers |
| `GET /api/drivers/{id}` | `driver:read` | | Driver, with `assignments` (current first, then newest) |
| `POST /api/drivers` | `driver:write` | `name` | 201: Driver |
| `PUT /api/drivers/{id}` | `driver:write` | `name`, `rowVersion` | Driver |
| `POST /api/drivers/{id}/archive`, `/restore` | `driver:write` | `rowVersion` | Driver |
| `PUT /api/drivers/{id}/user` | `driver:write` and `user:write` | `userId` (null unlinks), `rowVersion` | Driver |
| `GET /api/vehicles/{id}/assignments` | `vehicle:read` and `driver:read` | | The vehicle's assignments, current first, then newest |
| `POST /api/vehicle-assignments` | `vehicle:assign` | `vehicleId`, `driverId`, `startDate` (default today) | 201: Assignment |
| `POST /api/vehicle-assignments/{id}/end` | `vehicle:assign` | `endDate` (default today) | Assignment |

- **Driver:** `id`, `name`, `status`, `user` (`{ id, displayName }` or null), `currentVehicleCount`, `rowVersion`. **Assignment:** `id`, `vehicle` (`{ id, plate }`), `driver` (`{ id, name }`), `startDate`, `endDate`; who assigned and ended it, and when, are in `specs/maintenance-and-usage.md`, task 1.
- The vehicle list and page get `assignedDrivers` and `assignedToMe`, and the list the `assignedToMe` filter (4.5, read, above). Past drivers are only in the assignments, which need `driver:read`.
- `GET /api/auth/me` gets `driver` (`{ id, name }` or null), the driver linked to the signed-in user.
- **Errors:** another organisation's vehicle, driver or assignment is 404; another organisation's user is 400 on `userId`, the same as one that does not exist. A user already linked to another driver is 400 on `userId`. A second open assignment, and ending one that has ended, are 409. A date outside the rules of FR-V4 is 400 on its field. Assigning an archived driver or vehicle is 400 on `driverId` or `vehicleId`.
- **Races:** assigning takes the row locks of the vehicle, then the driver; archiving either takes its own, so no assignment stays open on an archived vehicle or driver.
- **Records and readings** (3.3) need `vehicle_record:write`. With `vehicle:write` they go on any vehicle the user can see; without it, only on a vehicle now assigned to the driver linked to the user (403 otherwise). The rule goes by permission, not by role name, so it holds for an organisation's own roles too. It is read from the database on each request, so ending an assignment takes effect at once.
- **Screens:** the Drivers page (the existing menu entry): list, search, active and archived; add and edit in a drawer, with the linked user for holders of `user:write`. The driver page: details and assignments, with Assign vehicle and End. The vehicle page: the current drivers, the history, Assign driver and End. Choosing a driver needs the driver list, so Assign driver shows only with `driver:read` too. Add record and Add reading show where the rule above allows them. The Vehicles page gets an "Assigned to me" filter for a user linked to a driver.
- **Demo data:** three or four drivers with assignments in each shared test organisation, some ended, one driver linked to the shared Organisation User. They are reseeded with the vehicles, and a visitor's change to them counts as one (`specs/demo-data.md`).

**Acceptance criteria**
1. An Org Admin adds a driver, links a user and assigns a vehicle; the vehicle page and the driver page both show it, and the history stays after it ends.
2. The date rules, the single link per user and the single open assignment hold, also for two requests at the same moment.
3. Archiving a driver or a vehicle ends its open assignments today, and neither can then be assigned, also when both happen at the same moment.
4. An Organisation User linked to a driver adds a record and a reading on that driver's vehicle; on any other vehicle they get 403. Once the assignment ends, the next request is 403.
5. A Fleet Manager adds drivers and assigns vehicles, and gets 403 on linking a user. A Compliance Auditor reads drivers and gets 403 on every write.
6. Someone with `vehicle:read` but not `driver:read` sees the current drivers' names on a vehicle, and gets 403 on the driver list and the history.
7. Another organisation's vehicle, driver, user or assignment cannot be read, linked, assigned or ended (a cross-tenant test per endpoint).
8. The pages work at 360 px, in light and dark.

## Vehicle photos, local deployment only (FR-V1)

Asked for by Hugo, 2026-12-14; for Hugo's review. It builds on receipts and photos (`specs/maintenance-and-usage.md`, "Vehicle log", task 3): the same switch, store, size limit, checks of the first bytes, and shrinking in the page. What follows is only what is new.

**What the user gets**
- **Adding:** the Add vehicle form and the vehicle page take photos, from the device or straight from the phone's camera. At most 5 for each vehicle.
- **The size, said before choosing:** "Photos over 1 MB are made smaller automatically, to under 1 MB, before they are sent" (the organisation's own limit). After choosing: the preview with the size before and after, such as "5.2 MB, sent as 640 KB".
- **Vehicles list:** a small photo to the left of the plate, 64 by 48 px, with rounded corners; on a phone, at the top left of the card. A vehicle without a photo has a quiet truck icon of the same size, so the plates stay in line.
- **Vehicle page:** the main photo beside the details, 4:3 and 320 px wide, with the others as small ones under it. On a phone the main photo is the full width, above the details.
- **Looking closer:** a click on any of them, also in the list, opens the large photo over the page, with previous and next, the number ("2 of 4"), and the plate. Escape, the close button or a click outside closes it; the arrow keys move.
- **The main photo** is the oldest one not removed. "Make main photo" is not built: remove and add again.

**Who:** adding and removing need `vehicle:write`, which the Org Admin and the Fleet Manager role have. No new role: Fleet Manager is already the one who manages vehicles, and an organisation that wants a narrower one makes it on the Roles page. Everyone who sees the vehicle sees its photos (3.6).

**On the live site** (no `Files__Path`): no photo, icon, or upload button anywhere, and the list and page look as they do today. The form says nothing about photos.

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `POST /api/vehicles/{id}/files` | `vehicle:write` | `file` and `thumbnail` (multipart) | 201: File |
| `GET /api/files/{id}` | as for seeing the vehicle | `size=small` for the small one; without it the large one | The picture |
| `POST /api/files/{id}/remove` | `vehicle:write` | | 204 |

- **The small picture:** a list of 20 vehicles must not load 20 MB, and the API has no picture library. So the page draws a second, small JPEG (at most 480 px on its long side) and sends it with the photo. The API checks it as it checks the photo, with 200 KB as its limit (400 on `thumbnail`), and stores it beside it.
- **Vehicle responses:** the list gives `mainPhotoId` (null for none), the vehicle page `photos` (as the files of an entry). Each is null or empty with files off.
- **A new vehicle's photos** are sent after the vehicle is saved, one by one. If one fails the vehicle stays, and the page says which photo was not added and opens the vehicle, where it can be added again.
- **An archived vehicle** keeps its photos; none can be added (400 on `file`).
- **Database:** `attachment` gets `vehicle_id` (nullable, composite foreign key with `tenant_id`). Its check becomes "exactly one of the three owners". No existing row changes.
- **Deployment:** Nginx allows the same upload size on this path too (`specs/maintenance-and-usage.md`), so Hugo merges the PR. The demo reseed deletes the photos of the shared test organisations with their vehicles.

**Acceptance criteria**
1. Locally, a 7 MB photo chosen in the Add vehicle form arrives under the organisation's limit, shows in the list and on the vehicle page, opens large on a click, and is still there after a restart.
2. With no `Files__Path`, no page shows anything of photos, the endpoint is 404 `files-disabled`, and adding a vehicle works as before.
3. A PDF, a renamed program, a photo over the limit, a thumbnail over 200 KB or missing, and a sixth photo are 400 on their field, with nothing left on disk.
4. The list asks for small pictures only, one for each vehicle with a photo.
5. A Driver opens the photos of an assigned vehicle (read only) and gets 404 on any other's; an Organisation User gets 403 on adding.
6. Another organisation's vehicle cannot be given a photo, and its photos cannot be opened or removed, large or small (cross-tenant tests).
7. When one of three photos of a new vehicle fails, the vehicle and the two others are there, and the page says so.
8. The large view works with the keyboard, at 360 px, and in light and dark.

## Driver licences and their reminder (FR-V4)

Asked for by Hugo, 2026-12-14; his decisions of the same day are marked. A driver adds the expiry date of their own licence; OdoKoru then warns before it expires, and an expired licence stops new assignments. It works on the live site too.

**What is stored** (Hugo): one optional date on the driver, `licenceExpiresOn`. A New Zealand card has an expiry date for each class and endorsement, in the table on its back (NZTA, "Your driver licence explained"), so the form asks for "the earliest expiry date of the classes you use for work".
- No licence number: NZTA tells drivers not to give it out without a genuine reason ("Keeping your driver licence details safe"), and the reminder does not need it. No class and no photo of the card either.
- A date in the past is taken, since it is what the card says.

**Who**

| | Sees it | Changes it |
|---|---|---|
| The driver, when their user is linked | their own, on Profile | their own |
| `driver:write` (Org Admin, Fleet Manager) | all | all, on the driver page |
| `driver:read` with all vehicles | all | no |
| Anyone else, also who sees the driver's name on a vehicle | no | no |

- A user with no linked driver has no licence card on Profile. An archived driver's date stays, without a reminder.
- Changes are in the audit log, like any of the driver's.

**The status**, a pure rule in Domain of the date and today (`IBusinessDate`), recalculated when the date changes and daily:

| Status | When | Shown as | To-do |
|---|---|---|---|
| none | no date | "Not given" | none |
| `ok` | more than 6 months away | the date | none |
| `renewable` | within 6 months | "Can be renewed" | low priority |
| `due_soon` | within 60 days | warning | normal priority |
| `overdue` | after the date; the day itself is still valid | error | high priority |

- **6 months** (Hugo: from the day it can be renewed): New South Wales takes a renewal up to 6 months early and keeps the expiry date (NSW Government, "Early or late renewal"). New Zealand takes one at any time, and within the last 12 months no time is lost (NZTA, "Renew your licence"). So from 6 months both can be renewed with nothing lost.
- **60 days:** NZTA sends its own reminder about 8 weeks before, and the new card takes 2 to 3 weeks (the same page). Both are settings of the product, not legal rules.

**The to-do:** one open for each driver, source `driver_licence`: "Driver licence of Tom Driver expires on 5 February 2027", or "expired on". Its priority follows the status. A later date on the driver closes it, or updates it when the new date is still within 6 months. Closed by hand, it stays closed until the date or the status changes, so a reminder dismissed at 6 months comes back at 60 days. Archiving the driver dismisses it.
- **Who sees it:** whoever sees the licence (the table above): the driver themself, holders of `driver:write`, and holders of `driver:read` whose roles cover all vehicles. It is closed by the driver or with `driver:write`.

**An expired licence stops new assignments** (Hugo)
- Assigning a vehicle to a driver whose licence is `overdue` today is 400 on `driverId`: "This driver's licence expired on 5 February 2027. Update the date once it is renewed." The form shows such a driver greyed out, with the reason. Nobody can pass over it: whoever may assign may also enter the new date.
- **Within 60 days** the form warns, and the vehicle can be assigned.
- **No date given:** the form says so, and the vehicle can be assigned. OdoKoru cannot say a licence is expired that it knows nothing about, and no fleet would be able to assign anything on the first day.
- **A vehicle the driver already has** is not taken away: the assignment says who has the vehicle, which stays true until they return it. The to-do becomes high priority, and the driver's dashboard and the vehicle page say: "Licence expired: must not drive."
- The check reads the date inside the assignment's transaction, under the driver's row lock, so a date changed at the same moment counts.
- Someone who may assign but not see licences gets the refusal without the date: "This driver's licence has expired."
- Comparing the licence's class with the vehicle is FR-V8, later.

**Grounds**, read 2026-12-14:
- **New Zealand:** a person may not drive on a road without an appropriate current driver licence (Land Transport Act 1998, s 5(1)(a)). That section is about the driver. The business has its own duty to keep workers and others safe, so far as is reasonably practicable, with safe systems of work (Health and Safety at Work Act 2015, s 36).
- **New South Wales:** nobody may drive unlicensed, nor "employ or permit" someone unlicensed to drive (Road Transport Act 2013, s 53(1)). Read on a law firm's page, since the official site could not be opened: check it there before the rule's source is written in the code.
- OdoKoru says that the licence date has passed; it gives no legal advice. None of these laws says that software must block an assignment: that is the product's choice.

**Shown:** a "Licence" column on the Drivers list and a line on the driver page; a card "Driver licences" on the dashboard (expired, due soon), opening the Drivers list with that filter; and for the driver, a line at the top of their own dashboard from `due_soon`, with a link to update the date.

| Method and path | Permission | Request | Response |
|---|---|---|---|
| `GET /api/auth/me/licence` | signed in, with a linked active driver (404 otherwise) | | `expiresOn`, `status`, `rowVersion` |
| `PUT /api/auth/me/licence` | the same | `expiresOn` (null clears it), `rowVersion` | the same |
| `PUT /api/drivers/{id}/licence` | `driver:write` | the same | Driver |

- The drivers list gets `licence` (null without the right to see it), a `licenceStatus` filter and the sort `licenceExpiresOn`. The list to choose a driver from when assigning says which are expired. The dashboard gets `driverLicences` (`overdue`, `dueSoon`), null without the right.
- **Shared test organisations:** a visitor may change a date there like the rest of the demo data, and it is reseeded.
- **Database:** `driver` gets one nullable column, `todo` a nullable `driver_id` (composite foreign key). No existing row changes. The demo data gives one driver a licence due soon and one an expired licence.

**Acceptance criteria**
1. A linked driver adds the date on Profile on a phone; the Org Admin sees it on the driver page, and the other way round.
2. The status changes on the right day, before and after each limit (6 months, 60 days, the expiry day and the day after), in the organisation's date and not UTC's.
3. Each status has the to-do of the table; saving the same date makes no second one; a date two years away closes it; dismissed at 6 months, it comes back at 60 days. The daily job does this as days pass.
4. With an expired licence, assigning is 400 on `driverId`, also when the date changes at the same moment; on the expiry day itself, with no date, and after the new date is entered it works.
5. A vehicle the driver already has stays assigned when the licence expires, and both pages say it.
6. A Driver sees only their own date and its to-do. A colleague's is 404, also on done and dismiss.
7. A user whose driver is unlinked or archived meanwhile gets 404 on the next request. A stale version is 409.
8. Another organisation's driver, licence and to-do cannot be read or changed (cross-tenant tests), and the daily job for one leaves the other's alone.
9. Works at 360 px, in light and dark, and on the live site.

**Order:** one PR for the photos and one for the licences, each with its API, pages and tests. No new package. Both run the reviewer: they touch what a user may see.
