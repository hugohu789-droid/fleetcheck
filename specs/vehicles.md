# Vehicles and drivers

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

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
  - **Start date:** today or earlier (to record history), never in the future. The same driver and vehicle cannot have two open assignments at once (409).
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

- **Vehicle summary:** `id`, `plate`, `assetType` (`vehicle`, `trailer`, `plant`), `make`, `model`, `year`, `jurisdictionCode`, `className`, `operationalStatus` (`in_service`, `off_road`, `archived`), `complianceStatus` (`ok`, `due_soon`, `overdue`, `unknown`), `reviewStatus` (`clear`, `needs_review`), `notRoadLegal` (FR-V7, worked out by the server), `nextDue` (the due item that falls due first: `obligationName`, `status`, `dueDate`, `dueOdometerKm`; or null), `assignedDrivers` (`[{ id, name }]`, the drivers currently assigned; shown to everyone who can see the vehicle, FR-V4), `assignedToMe` (true when one of them is the driver linked to the signed-in user, 3.4).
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
- **Screens:** the Vehicles page (the existing menu entry): `DataTable` with search, filters, sort and status tags, each plate a link. The vehicle page: plate, make, model and year in the header with the status tags; cards for details, due items, compliance records (history) and odometer readings.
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

- **Driver:** `id`, `name`, `status`, `user` (`{ id, displayName }` or null), `currentVehicleCount`, `rowVersion`. **Assignment:** `id`, `vehicle` (`{ id, plate }`), `driver` (`{ id, name }`), `startDate`, `endDate`.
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
