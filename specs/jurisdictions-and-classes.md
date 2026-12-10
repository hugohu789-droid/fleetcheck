# Jurisdictions and vehicle classes

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.4 Jurisdictions and vehicle classes
- FR-J1 Jurisdictions form a tree: country, then state or region (e.g. `NZ`, `AU`, `AU-QLD`). Rules and classes can be set at either level. A state inherits its country's rules. A state rule replaces a country rule only when it says so explicitly (see FR-C6); being at a lower level is not enough.
- FR-J2 The Super Admin maintains **default vehicle classes** per jurisdiction: code, name, description, GVM range, number of axles, attributes that apply (e.g. seats, towing capacity) and default obligation settings.
- FR-J3 When an organisation is created, the defaults for its jurisdiction are **copied** into the organisation's own classes, keeping a link to the default they came from.
- FR-J4 An Org Admin can rename, adjust reminder thresholds, hide classes, or add their own classes. Changes affect only their organisation.
- FR-J5 When the Super Admin updates a default class, organisations that have not changed that class get the update; those that have are flagged "default changed" and can review the difference and accept or keep their version.

### 8.2 Vehicle classes: defaults plus organisation copies
This is the "default parameters that each organisation adjusts" requirement.
1. `vehicle_class_default` holds the platform's classes per jurisdiction.
2. When an organisation is created, each default for its jurisdiction is copied into `vehicle_class` with `source_default_id`.
3. An organisation edits only its own copy; `is_customised` turns true.
4. When a default changes, uncustomised copies are updated automatically; customised copies are flagged so the Org Admin can compare and decide.
This keeps each organisation's data independent, makes queries simple (no merging at read time), and still lets the platform roll out improvements.
