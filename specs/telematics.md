# Telematics (GPS) integration (later)

Part of the FleetCheck spec (index: `SPEC.md`). Section numbers and requirement IDs are kept from the single SPEC.md, so a reference such as "SPEC 7.1" or "FR-C4a" still points here.

### 4.10 Telematics (GPS) integration and data sources
Vehicle data can be updated by hand or automatically from GPS and telematics devices.

- FR-G1 **Devices**: Org Admins register devices (provider, device ID, SIM or serial, status) and link each device to one vehicle at a time, with link history.
- FR-G2 **Ingestion**: a provider-neutral endpoint receives readings by webhook (`POST /api/telematics/{provider}/events`, authenticated with a per-organisation API key and HMAC signature). Polling providers are supported by a background job. Each provider has an adapter that maps its format to the internal model, so adding a provider does not change the core. The organisation is taken from the API key, never from the message body, and the device must belong to that organisation.
- FR-G2a **Replay protection.** The HMAC proves who sent a message, not that it is new. The signature also covers a timestamp header; requests more than 5 minutes old (configurable) are rejected. Every event has an ID (from the provider, or a hash of device, time and content when the provider sends none), and an ID already seen is ignored.
- FR-G2b **Delivery problems** and the expected behaviour:

  | Case | Expected behaviour |
  |---|---|
  | The same event is sent twice | Stored once; no second usage record or extra distance (unique key on provider, device and event ID) |
  | An older event arrives late | Kept in the history, but does not overwrite a newer live state (compare event time with the live state's time) |
  | Same time, different sources (e.g. manual and telematics odometer) | Both kept; the source priority set per organisation decides the current value (default: telematics). If they differ by more than a threshold, a to-do asks for review |
  | A signed request is replayed | Rejected by the timestamp window and the event ID check (FR-G2a) |
  | Position jumps (implied speed above 250 km/h, configurable) | The point is stored and marked as an anomaly; it is not used for distance or trips, and the map does not jump to it |
  | Odometer goes down | Rejected and logged (FR-V3a) |
- FR-G3 **Data received**: position (latitude, longitude, speed, heading), odometer, engine hours, ignition on and off, trip start and end, fuel level or battery charge where available.
- FR-G4 **Automatic updates**: new readings update the vehicle's current odometer, engine hours and last known position, recalculate km-based due items (RUC, services), and create usage records from trips.
- FR-G5 **Manual and automatic data together**: every updatable fact stores its value, source (`manual`, `telematics`, `import`), who or which device set it, and when.
  - The reading with the newest **event time** (not arrival time) wins, subject to the rules in FR-G2b.
  - An odometer reading lower than the previous one is rejected and logged (FR-V3a).
  - A manual value can be marked as an override; it stays until a newer telematics reading arrives or the override is removed.
  - The vehicle page shows the source and time next to each value.
- FR-G6 Raw telematics messages are stored for 90 days for troubleshooting; processed readings are kept long term in time-series tables.
- FR-G7 **Vehicle simulator**: generates live vehicle data so the demo works without real hardware.
  - Each simulated vehicle follows a route stored in the repository (GeoJSON road routes in Auckland, Tauranga and Sydney), with realistic speed, stops, ignition on and off, and parking periods.
  - It produces position every 5 seconds while moving (configurable), and odometer, engine hours and fuel or battery level that change consistently with the distance driven.
  - **It sends its data through the same webhook endpoint, adapter and HMAC signing as a real provider.** The rest of the system cannot tell the difference, so the demo exercises the real ingestion path.
  - Runs as a separate background service. Controls: the Super Admin starts or stops it globally and sets the speed factor (e.g. 10x); an Org Admin switches it on for their organisation and chooses which vehicles are simulated.
  - Simulation is reproducible from a seed, so tests can replay the same trips.
  - To stay within free hosting limits it runs only while at least one dashboard map is open (or on a schedule), and stops when idle.
- FR-G9 **Real-time push**: after a reading is processed, the server pushes the update to connected browsers with SignalR (WebSockets, with fallback). Each organisation is a SignalR group. **The server adds a connection to its group from the signed-in user's token**; the client cannot choose or name a group. Messages are throttled to at most one per vehicle per second.
- FR-G10 **Storage**: the latest state of each vehicle is kept in `vehicle_live_state` (one row per vehicle, updated in place). Position history is stored sampled (at most one point every 30 seconds while moving, plus every trip start and end) to keep the free database small.
- FR-G8 Integration status page: last message per device, error count, and the latest errors.
