# Zarr Calendar Integration

## Purpose

Zurvan can independently receive approved calendar events from Zarr and schedule local reminders. Zarr does not need to be open for an already imported reminder to fire.

## Connection

In Zarr, an Owner or Administrator creates a Zurvan connection and grants at least:

- `calendar.events.read`
- `calendar.reminders.read`

The user copies the one-time integration token and the Zarr API base URL into Zurvan Settings → اتصال به زر.

Android stores the token through `ZurvanCloudSecureStore`, which encrypts it with an Android Keystore AES-GCM key. The base URL and last-sync status are stored in app preferences.

## Android background behavior

- WorkManager schedules a unique periodic sync with a 15-minute minimum interval.
- A connected-network constraint avoids needless offline attempts.
- The worker fetches the next 90 days plus a short past window from `GET /api/ecosystem/v1/calendar`.
- Only events with an approved reminder lead time are imported.
- Imported reminders use stable `zarr_<event-id>_<lead-minutes>` identifiers.
- Each sync replaces only Zarr-origin reminders; user-created reminders remain untouched.
- The worker schedules each reminder with the existing Android AlarmManager scheduler.
- Once scheduled, AlarmManager can deliver the notification while Zurvan and Zarr interfaces are closed.

## Security and privacy

- The connector is read-only.
- No accounting journal, payment or inventory data is imported.
- Event details are not needed for notifications; reminder titles are marked private.
- Tokens are never written to ordinary preferences or logs.
- The user can disconnect from Zurvan Settings, cancel background work and remove imported Zarr reminders.
- If the Zarr token is revoked or its reminder scope is removed, the next sync reports an authorization error and stops importing.

## Network requirement

The Zarr desktop UI does not need to stay open, but the Zarr API host must remain reachable when Zurvan syncs. Zarr's development default is loopback-only and cannot be reached from a physical phone. Cross-device use requires a reachable HTTPS API host. The Android app rejects arbitrary cleartext HTTP URLs; only emulator/local development hosts are allowed.

## Current implementation boundary

Implemented:

- Android secure connection settings;
- periodic and manual WorkManager synchronization;
- local reminder import and stable de-duplication;
- independent AlarmManager scheduling.

Follow-up:

- Windows desktop connector using the existing Windows scheduled-reminder infrastructure;
- status and event-revision reconciliation across multiple Zurvan devices;
- richer event display (the current Android connector imports reminders only).
