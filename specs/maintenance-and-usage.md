# Maintenance, costs and usage history (later)

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.9 Maintenance, costs and usage history
Org Admins can manage these for all vehicles; Org Users for their assigned vehicles, through the driver linked to them (3.4; they can edit and delete only their own entries, within 7 days).

- FR-M1 **Maintenance records**: date, odometer, type (from the data dictionary: scheduled service, repair, tyres, battery, inspection), description, workshop, parts, labour, cost, next service due by date and/or km, attachments (invoice, photos).
- FR-M2 **Service schedules**: each vehicle can have a service interval (e.g. every 10,000 km or 12 months, whichever comes first). The next service is a due item like any compliance obligation, so it appears in to-dos and dashboards.
- FR-M3 **Costs**: date, category (fuel, charging, road user charges, tolls, parking, insurance, registration, repairs, other), amount, GST, supplier, payment method, receipt attachment, optional fuel litres or kWh and odometer. Maintenance costs are linked to their maintenance record, not entered twice.
- FR-M4 **Usage history**: who used the vehicle and when: driver (FR-V4), start and end time, start and end odometer, purpose (business, private, travel to work), notes. Entered by hand or created from telematics trips.
- FR-M5 Cost reports on the dashboard: cost per vehicle, per category and per month; cost per km where odometer data allows.
