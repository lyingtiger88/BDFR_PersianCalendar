# Planner expansion: work and travel parity

Status: implementation baseline / design contract. No feature in this document is considered implemented until it exists and is verified on both Windows and Android.

## Product decision

The existing **برنامه‌ها / Planner** area is a container for multiple independent planning systems:
- Personal Kanban (existing)
- Work planning (new)
- Travel planning (new)
- Future planning systems may be added without redesigning the navigation model.

Windows and Android must expose the same capabilities and compatible data semantics. Platform-native presentation is allowed; platform-exclusive features are not. Calendar integration is shared: work and travel entries appear in the primary calendar with distinct, recognizable icons/emoji.

## Findings from the current source

- Windows currently routes **برنامه‌ها** directly to `BuildPersonalKanbanPage()` in `MainWindow.Modules.cs`.
- Android has a local planner view in `ZurvanPlanningViews.kt`; its `LocalPlan` model in `AppModels.kt` stores hour and minute separately.
- Windows core `CalendarEvent` uses `TimeOnly`, which can represent seconds, but persistence, parsing, UI controls and Android models must be audited before claiming second-level scheduling works end-to-end.
- Windows personal Kanban has its own local data model in `MainWindow.Kanban.cs`; it must remain intact as one planner system, not be conflated with work planning.
- Android planning records are currently persisted by `AndroidLocalRepository`; migration and compatibility with existing local records are required.
- The current Windows/Android persistence paths are not yet a unified cross-device source of truth. Cross-device sync must not be claimed until verified.

## Shared functional contract

### Work planning
- Projects, work items, tasks, milestones, priorities, status, deadlines, dependencies, notes and attachments.
- Scheduling precision down to seconds, including storage, parsing, display, reminders and round-trip tests on both platforms.
- Calendar entries use a dedicated work icon and link back to the originating work item.
- Work planning must coexist with, not replace, personal Kanban.

### Travel planning
- A persistent travel record with title, dates, travelers, origin, destinations and itinerary.
- Day-by-day schedule, activities, stops, routes and transport segments; map view and destination coordinates.
- Per-destination/per-date weather snapshots, refreshed every eight hours while a trip is active or upcoming, subject to provider availability and platform background-execution limits.
- Compare refreshed weather with the prior snapshot. Notify only for material changes (e.g. severe weather, meaningful temperature shifts, rain affecting outdoor plans); retain the change history.
- Day cards show itinerary, destination, route context and latest weather.
- Readiness guidance based on destination, dates and weather (clothing, equipment, safety and preparation), with user-editable smart packing checklist.
- Budget, expense categories, actual expenses, reservations, accommodation, tickets, documents and attachments.
- Travel companions, shared responsibilities and expense splitting.
- Alternative activities for disruptions such as weather changes, route closure or delays.
- Destination discovery and activity suggestions are a later extension; recommendations must be distinguishable from confirmed bookings or verified facts.

### Calendar integration
- Work and travel entries appear in the primary calendar on both platforms with distinct icons/emoji.
- Selecting an entry opens its source item.
- Existing calendar events, tasks, reminders and Kanban data must remain compatible.

## Architecture and data rules

- Keep Kanban, Work Planning and Travel Planning as separate planner types under a common Planner navigation shell.
- Define platform-neutral domain contracts and stable IDs before adding platform UI.
- Store timestamps with explicit timezone/offset semantics; do not use locale-formatted strings as persistence keys. Work scheduling must preserve seconds.
- Model trips, itinerary days, destinations, route segments, weather observations/alerts, readiness suggestions, checklist entries, budgets/expenses, reservations/documents and companion assignments as related records, not one opaque JSON blob.
- Preserve offline-first behavior. External maps/weather/recommendation providers are adapters; core trip and work data remain usable offline.
- Weather refresh cadence is a target, not a guarantee: document OS background limits, provider quotas and last-successful-refresh time. Never fabricate weather when offline or provider data is stale.
- Use additive database migrations and explicit Android preference/data migration. Existing users' records must survive upgrades.
- No secrets or provider API keys in the client or repository.

## Delivery sequence

1. **Foundation:** inventory both persistence implementations and calendar projections; agree domain IDs, timestamps, migration strategy and provider interfaces.
2. **Planner shell:** expose Kanban, Work and Travel as peer systems on Windows and Android; retain Kanban behavior and data.
3. **Work planning:** shared work/project/task model, second-precision schedule, reminders and calendar projection; parity tests.
4. **Travel core:** trip, itinerary/day, destination, route and map-provider abstraction; parity tests.
5. **Weather and readiness:** eight-hour refresh policy, material-change detection, alerts, day-card weather, preparation advice and smart checklist.
6. **Trip operations:** budget/expenses, reservations/documents, companions, shared tasks and alternatives.
7. **Hardening:** migration tests, offline tests, time-zone/DST tests, background refresh tests, accessibility/RTL and Windows/Android acceptance builds.

## Acceptance gates

A capability is complete only when:
- Windows and Android both implement it.
- Create/read/update/delete and upgrade migration tests pass where applicable.
- Data survives app restart and offline use.
- Calendar projection and navigation work on both platforms.
- No regression in Kanban, existing plans, reminders or calendar.
- CI produces successful Windows and Android build artifacts for the candidate commit.

## Current implementation status

- [x] Created an isolated feature branch from `main`.
- [x] Audited the current Planner entry points and core/local plan models.
- [ ] Shared domain models and persistence migrations.
- [ ] Planner shell with Kanban / Work / Travel on both platforms.
- [ ] Work planning and second-level scheduling.
- [ ] Travel records, itinerary and map integration.
- [ ] Weather refresh, material-change alerts and preparation checklist.
- [ ] Budget, bookings, documents, companions and alternatives.
- [ ] Windows and Android CI builds and device-level acceptance.

This document is a delivery contract and audit baseline, not a claim that the listed product features have shipped.
