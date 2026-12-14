# Compliance engine and rule packs

Part of the product spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.6 Compliance engine
- FR-C1 For each vehicle, pick the rule pack for its jurisdiction (state first, then country) and evaluate each rule that is in effect on the evaluation date.
- FR-C2 A rule returns: applies or not, next due date and/or due odometer, and a plain-language reason with the rule's source.
- FR-C3 Status: `overdue`, `due_soon` (within the organisation's threshold, default 30 days or 1,000 km), `ok`, `not_applicable`, `missing_data` (e.g. no first registration date). `missing_data` names the fact that is missing, so the user knows what to enter.
- FR-C3a **A due item can have more than one limit**: a date, a distance and engine hours (for example "12 months or 10,000 km"). Each limit is kept and shown separately; the item becomes due when **any** of them is reached. Dates, kilometres and hours are never compared with each other.
- FR-C4 Rules are versioned with effective-from and effective-to dates, so a rule change applies from the right date.
- FR-C4a **Rule changes do not rewrite existing certificates.** When a compliance record holds the expiry date printed on the certificate or label, that date is the due date until a new record replaces it. A new rule interval applies from the next inspection on or after the rule's effective date. The engine calculates a due date from rules only when no record gives one.
- FR-C5 Due items are recalculated when vehicle data or records change, and by a daily job. Recalculation may change calculated due dates; it never changes dates stored on compliance records (FR-C4a). A test checks that a WoF issued in October 2026 keeps its printed expiry after the 1 November 2026 rule change.
- FR-C6 **Overlapping rules.** When more than one rule applies to the same obligation, the relationship between them is declared in the rule pack, not guessed from the jurisdiction level:

  | Relationship | Meaning | Engine behaviour |
  |---|---|---|
  | `replaces` | One rule explicitly replaces another (e.g. a state rule that replaces the country rule, or a rental rule that replaces the general WoF rule) | Only the replacing rule is used; the reason shows which rule it replaced |
  | Cumulative (the default) | Both requirements must be met | Both produce due items |
  | Exclusive group | Only one rule in the group should ever apply | If more than one matches, the facts or the rule pack are wrong: this is a **conflict** |

  A conflict is also raised when the vehicle's facts match more than one vehicle class. Only conflicts go to a person; the other cases are handled automatically, so customers are not asked to interpret regulations.

  When there is a conflict:
  - The engine does not pick a rule silently. The vehicle's review status becomes **Needs review**, and the matching rules are shown side by side with their reasons and due dates.
  - It is shown **in red** everywhere the vehicle appears: vehicle list, vehicle page, dashboard and map marker, with a banner on the vehicle page explaining the conflict.
  - A high-priority to-do is created for the Org Admins of the organisation.
  - Until it is resolved, the due item is **provisional** and uses the strictest result **for each kind of limit separately**: the earliest date, the lowest distance and the lowest engine hours from the matching rules (FR-C3a). It becomes due when any of these is reached.
  - **Only an Org Admin can resolve it**, by choosing the vehicle class or the rule that applies and entering a reason. The decision, who made it and when are saved and written to the audit log.
  - **The vehicle cannot be returned to service while it is under review** (FR-V9).
  - The decision is re-checked when the vehicle's facts, its class or the rule pack change. If the conflict is no longer the same, the vehicle returns to Needs review.
  - Tests cover: replaces, cumulative and exclusive cases; conflict detected; red status; return to service blocked; provisional limits per kind; resolution by Org Admin only; Org User cannot resolve; re-opening after a fact change.
- FR-C7 Units and formats follow the jurisdiction (km in NZ and Australia; miles possible for future jurisdictions).
- FR-C8 The Super Admin can view rule packs and their versions. Rule logic lives in code (with parameters in the database), not in user-written scripts.

## 9. Rule packs

### 9.0 New Zealand

Based on the light vehicle inspection changes that took effect from 1 November 2026. Each rule cites its source in code comments and tests, and must be checked against NZTA before real use.

Transition: the new intervals apply from the first inspection on or after 1 November 2026 (or 1 November 2027 for phase 2). A WoF issued before the change keeps the expiry date on its label (FR-C4a).

| Rule | Applies to | Calculation |
|---|---|---|
| WoF, new vehicle | Light vehicle first registered on or after 1 Nov 2026 | Second WoF due 4 years after first registration |
| WoF, 4 to 14 years, phase 1 | Light vehicle aged 4 to 14, registered on or after 1 Nov 2019 | Every 2 years from 1 Nov 2026 |
| WoF, 4 to 14 years, phase 2 | Light vehicle aged 4 to 14, registered on or after 1 Nov 2013 | Annual until 1 Nov 2027, then every 2 years |
| WoF, over 14 years | Light vehicle older than 14 years | Annual |
| WoF, pre-2000 | Light vehicle first registered before 1 Jan 2000 | Annual |
| CoF A, rental | Light rental vehicle | Annual |
| Rego | All registered vehicles | Licence expiry date entered by the user |
| RUC | Diesel vehicles and EVs | Due when the odometer reaches the RUC licence end reading |
| CoF, heavy | GVM over 3,500 kg | Interval is a rule parameter (to be confirmed against NZTA) |
| Driver licence | Drivers | Licence expiry date |

### 9.1 Australia, New South Wales rule pack

Included to show that rules differ by state and that a state inherits from its country. Simplified for the demo; each rule must be checked against Transport for NSW and the National Heavy Vehicle Regulator before real use.

| Rule | Applies to | Calculation |
|---|---|---|
| Registration | All registered vehicles | Registration expiry date entered by the user (3, 6 or 12 month terms) |
| Safety check (eSafety check, formerly pink slip) | Light vehicles more than 5 years old, except public passenger vehicles | A safety inspection report is needed to renew registration. It is valid for 6 months from issue and must be used to renew within that time. Due date = registration expiry; the check counts as met if a report was issued in the 6 months before the renewal. Whether a check is needed is confirmed by the renewal notice, so the user can mark it as not required |
| Heavy vehicle inspection | Heavy vehicles (GVM over 4.5 t) | Interval as a rule parameter (to be confirmed) |
| Driver licence | Drivers | Licence expiry date |

The product reminds users 6 weeks before registration expiry to book the safety check. That 6 weeks is a reminder setting of the product (organisation setting), not a legal rule, and is kept separate from the 6-month validity in the rule.

The AU country level holds shared defaults (vehicle classes based on national categories); NSW overrides what is different. Adding another state means adding a rule pack and, if needed, class overrides.

Edge cases to test: exactly 4 or 14 years old; missing first registration date; imported vehicle with an earlier overseas registration; record entered before a rule change (expiry kept, FR-C4a); RUC vehicle with no odometer readings; time zones around midnight; NSW safety report older than 6 months at renewal; public passenger vehicle excluded.

## Demo v1

Proposed 2026-12-10, for Hugo's review. Task 3. Where this part differs from the text above, this part wins for Demo v1.

**Scope.** WoF, CoF, RUC and registration, for NZ vehicles, and registration for NSW vehicles. Every due date comes from a record's printed expiry (FR-C4a) or, for one case, from the first registration date; Demo v1 does not calculate a next inspection from the 9.0 intervals, so the phase 1 and phase 2 interval tables wait until after Demo v1. Also after Demo v1: rule conflicts and Needs review (FR-C6), vehicle classes, the NSW safety check and heavy vehicle inspection, driver licences, rule versions shown to the Super Admin (FR-C8), organisation thresholds.

**Rules.** A light vehicle has a GVM of 3,500 kg or less. "Latest record" means the vehicle's record for that obligation with the latest `issuedOn`.

| Code | Jurisdiction | Applies when | Due |
|---|---|---|---|
| `rego` (Registration) | `NZ`, `AU-NSW` | always | the latest `rego` record's `expiryDate`; none: `missing_data`, "registration expiry date" |
| `wof` (Warrant of Fitness) | `NZ` | light, and `use` is not `rental` | the latest `wof` record's `expiryDate`; none and the first registration (`firstRegisteredAnywhere`, or `firstRegisteredNz` when that is not known) on or after 2026-11-01: that date plus 4 years (9.0, new vehicle; NZTA counts from first registration "here or overseas", Hugo, 2026-12-11); none otherwise: `missing_data`, "last WoF expiry date" |
| `cof` (Certificate of Fitness) | `NZ` | GVM over 3,500 kg, or light and `use` is `rental` (CoF A, which replaces the WoF, FR-C6's own example) | the latest `cof` record's `expiryDate`; none: `missing_data`, "last CoF expiry date" |
| `ruc` (Road user charges) | `NZ` | `fuelType` is `diesel`; or `electric` with a GVM over 1,000 kg and up to 3,500 kg; or any other fuel with a GVM over 3,500 kg (NZTA, About RUC; Hugo, 2026-12-11) | `dueOdometerKm` is the latest `ruc` record's `endOdometerKm`; no record: `missing_data`, "RUC licence end reading"; no odometer reading: `missing_data`, "odometer reading" |

- A rule that does not apply gives no due item (`not_applicable` items are not stored or shown).
- Each rule cites its source page (NZTA, Transport for NSW) with the date checked, in a code comment and its tests. If a page contradicts this table, stop and ask.

**Status** (FR-C3), with today from `IBusinessDate`, the organisation's date in its time zone. Demo v1 adds `time_zone` to the organisation (IANA name, default `Pacific/Auckland`, which both shared test organisations use).
- `overdue`: today is after `dueDate`, or the latest reading is at or above `dueOdometerKm`. The expiry day itself is still valid.
- `due_soon`: `dueDate` is within 30 days of today (today plus 30 included), or the latest reading is within 1,000 km of `dueOdometerKm`. Fixed thresholds in Demo v1.
- `ok`: otherwise.
- **Vehicle compliance status:** the worst due item wins, in this order: `overdue`, `due_soon`, `unknown` (any `missing_data`), `ok`. A vehicle with no due items is `ok`.
- **Not road legal** (FR-V7): an overdue `rego`, `wof` or `cof`.
- **Reason:** one plain-language English sentence naming the rule, the date or reading and its source, for example "WoF expires on 2 March 2027 (WoF record 123456, issued 2 March 2026)"; from the day after the date it says "expired on" (Hugo, 2026-12-14). Translating reasons comes later.

**Storage and recalculation** (FR-C5). Due items are stored in `due_item` (tenant-owned), so lists can filter and sort in the database. A vehicle's due items are recalculated in the same transaction when the vehicle is created or edited, or a record or reading is added. A daily background job recalculates every vehicle of every organisation, each inside `TenantScope.For` that organisation, so statuses move as days pass. The engine itself is pure Domain code: facts, records, latest reading and today in; due items out.

Decided while building task 3:
- **Next due** (`nextDue` on the list and the vehicle): the due item with the earliest `dueDate`; of two on the same day, the worse status. An item with no due date (a RUC licence, or missing data) is never the next due, since a distance is never compared with a date (FR-C3a); its status still counts towards the vehicle's.
- **An old reading:** beside a distance limit, the vehicle page says how old the latest reading is once it is more than 30 days old, and offers to add one. The status does not change. The 30 days are the product's choice, not a legal rule (Hugo, 2026-12-14).
- **RUC with an end reading but no odometer reading** keeps `dueOdometerKm` as its limit while its status is `missing_data`.
- **A WoF with no record** for a vehicle first registered (here or overseas) before 2026-11-01, or with no first registration date, is `missing_data`.
- **Sources** were read on 2026-12-11. Two pages differed from the first version of the table and Hugo decided (2026-12-11): the new-vehicle WoF counts from the first registration anywhere, and RUC follows NZTA's About RUC (the table above). What the fuel types cannot express is on the known-issues list.
- **Due items are not in the audit log**: they are calculated from the vehicle and its records, which are, and the daily job rewrites them as days pass. An obligation that stops applying (the fuel type or use changed) has its item deleted.
- `IBusinessDate.TodayIn(timeZone)` gives the organisation's date; `Today` stays for checks where a day either way does not matter (the latest model year).

**Shown on:** the Vehicles list (status tag, not road legal in red, next due), the vehicle page's due items card (each limit separately, the reason and the source link) and the status filters and sorts of `specs/vehicles.md`.

**Acceptance criteria** (Domain tests from the table, integration tests for recalculation)
1. Each row of the table, with and without a record, gives the due item described.
2. On the expiry day the item is not overdue; the next day it is. 30 days before and 31 days before are `due_soon` and `ok`; 1,000 km and 1,001 km before the end reading likewise.
3. A light rental gets a CoF and no WoF; a heavy vehicle gets a CoF; an NSW vehicle gets registration only; a petrol car gets no RUC.
4. A WoF issued in October 2026 keeps its printed expiry after 1 November 2026 (FR-C5's named test).
5. The latest record by `issuedOn` wins over an older one entered later.
6. `IBusinessDate` gives the organisation's date around midnight in Auckland (a test either side of midnight).
7. Adding a record or reading changes the stored due items and the vehicle's status at once; the daily job for Kauri Freight leaves Harbour Rentals' rows untouched (cross-tenant test).
8. A not-road-legal vehicle cannot be moved to `in_service` (400 on `operationalStatus`).
