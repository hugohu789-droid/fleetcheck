# Database design

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

## 8. Database design

PostgreSQL on Neon. Conventions:
- Primary keys are UUIDs; tables and columns in `snake_case`.
- Every table has `created_at`, `created_by`, `updated_at`, `updated_by`.
- No physical delete of business data: records are archived with a status; there is no generic soft-delete column (`docs/database.md`). The one exception is the demo reseed of the shared test organisations (`specs/demo-data.md`).
- Tenant-owned tables have `tenant_id` with an index.
- Optimistic concurrency with a row version column.
- Extensible attributes in `jsonb` columns, validated against a schema stored with the vehicle class.

### 8.1 Main tables

| Area | Tables |
|---|---|
| Platform | `tenant` |
| Subscriptions (tenant-owned, FR-T2, FR-T3) | `subscription`, `subscription_history`, `subscription_payment` |
| Identity and RBAC | `app_user`, `platform_user`, `role`, `permission`, `role_permission`, `user_role`, `platform_user_role`, `menu`, `refresh_token`, `platform_refresh_token` |
| Reference data | `jurisdiction` (tree), `dict_type`, `dict_item`, `system_parameter`, `tenant_setting` |
| Vehicle classes | `vehicle_class_default` (per jurisdiction), `vehicle_class` (per tenant, with `source_default_id` and `is_customised`) |
| Rules | `obligation_type`, `rule_pack` (per jurisdiction), `rule_version` (effective dates, parameters as `jsonb`), `rule_relation` (replaces, exclusive group) |
| Fleet | `vehicle` (with `operational_status`; compliance and review status are calculated), `driver` (name, optional `user_id`, status), `vehicle_assignment` (vehicle, driver, start and end date; FR-V4), `compliance_record`, `odometer_reading`, `attachment`, `rule_review` (conflict, decision, reason, decided by and at), later `meter_change_event` |
| Results and work | `due_item`, `todo`, `notification` |
| Maintenance, costs, usage | `service_schedule`, `maintenance_record`, `cost_entry`, `usage_record` |
| Telematics | `telematics_provider`, `telematics_device`, `device_vehicle_link`, `telematics_raw_message` (unique on provider, device and event ID), `vehicle_live_state` (latest state per vehicle), `vehicle_position` (sampled time series), `vehicle_reading` (odometer, engine hours; time series), `trip`, `geocode_cache` |
| Simulator | `sim_route` (GeoJSON), `sim_vehicle` (vehicle, route, seed, enabled) |
| Logs | `audit_log`, `platform_audit_log`, `security_log`, `platform_security_log`, `integration_log` |
| Announcements | `announcement`, `announcement_audience` (role and jurisdiction filters), `announcement_read` (user, read at) |
| Later | `report_job` |

### 8.3 Data dictionary or something better?
A single data dictionary for everything is simple but loses type safety and relationships. The design uses three tools, each for what it does best:

| Kind of data | Where | Examples |
|---|---|---|
| Simple lists of values shown in drop-downs | Data dictionary: `dict_type` + `dict_item` (code, label, sort order, active, optional `jsonb` extra) | Fuel types, vehicle use, payment methods, licence classes, to-do priorities |
| Settings with one value | `system_parameter` (key, typed value as `jsonb`, description) and `tenant_setting` (per organisation override) | Reminder thresholds, token lifetimes, default page size, shared accounts switched on |
| Business data with rules and relationships | Proper tables | Jurisdictions, vehicle classes, obligation types, rule versions, subscription plans |

The front end loads dictionaries once through `useDict` and caches them; `DictSelect` renders a drop-down from a dictionary type code. Codes, not labels, are stored in business tables.
