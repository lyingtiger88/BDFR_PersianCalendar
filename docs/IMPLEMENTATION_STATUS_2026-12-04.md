# Implementation status — 2026-12-04

This pass is source-only. The user has not authorized a new build, package, device install, production deployment, or live Supabase mutation. Do not start those actions until explicitly requested.

## Implemented in repository source

- Android and Windows Kanban now store typed custom-field metadata (text, number, date, boolean) while treating legacy fields without type metadata as text. Windows validates field definitions before applying them to the in-memory card.
- Android and Windows Kanban now support multiple named checklist groups. Legacy single-checklist records are mapped to a default group when read.
- Windows Kanban ZIP backup/restore includes metadata and private attachment bytes, validates manifest references and archive paths, stages imports before replacement, limits archive entries and file sizes, and bounds decompressed streams.
- Android theme ZIP import has strict entry-count, path/name, size, duplicate, MIME and image-dimension checks.
- Android Kanban ZIP import has an archive-entry count cap and bounded decompression.
- Companion's deterministic merge policy is covered by added smoke cases for newer revisions, concurrent edits, identical content and delete precedence.
- Occasion source-calendar origin resolution is covered by smoke cases for explicit Persian/Hijri metadata and unknown titles.
- The device-trial endpoint source no longer accepts caller-provided expiry shortening and no longer creates persistent clock rows for unregistered fingerprints. It returns a non-persistent first-run response; the authenticated trial-start flow registers the device.

## Verified by read-only inspection

- Supabase RLS is enabled on the reviewed public tables.
- 58 RLS-enabled tables have no policies and no direct grants to anon, authenticated, or PUBLIC; these remain service-only and should not receive blanket client policies.
- zurvan_special_ranks has no policies but has unnecessary anon/authenticated grants; RLS currently denies access, but grants should be revoked in an approved migration if direct client reads are not required.
- zurvan_celebration_schedules has four owner/creator policies; the creator predicate is used by those policies.
- The SECURITY DEFINER warning for zurvan_is_creator() is connected to those policies. Do not revoke its execution grant without migrating the function and all dependent policies together.
- Supabase Auth leaked-password protection is disabled.

## Not complete / external or acceptance dependent

- Production deployment of the hardened trial endpoint and any database migration or grant changes.
- Supabase Auth dashboard setting changes.
- Live Companion LAN pairing/transport, trusted-device persistence, background sync, relay and interactive conflict resolution.
- Team Kanban ACL, cross-device board sync, project/board hierarchy semantics and alternate views.
- Runtime/device verification of checklist and typed-field editors, Kanban ZIP round trips, corrupted/oversized ZIP cases, RTL/accessibility and restart durability.
- Trial anti-tamper tests across reinstall, account switching, clock changes, concurrent claims and device attestation.
- iOS parity, platform signing, store distribution, production payment/webhook and deployment checks.

## Build and deployment gate

No new build or production deployment is authorized by this status note. Source edits and documentation commits do not constitute a verified release. Keep all unverified items unchecked in the roadmap.
