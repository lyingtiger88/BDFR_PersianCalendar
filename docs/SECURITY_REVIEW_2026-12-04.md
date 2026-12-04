# Zurvan security review — 2026-12-04

Scope: read-only inspection of the connected Supabase project and static review of the current repository. No production schema, auth setting, function deployment, or user data was changed in this review.

## Supabase findings

### RLS and table grants

A catalog query inspected all RLS-enabled tables in the `public` schema and their grants to `anon`, `authenticated`, and `PUBLIC`.

- 58 RLS-enabled tables had no policies and no direct grants to `anon`, `authenticated`, or `PUBLIC`. These are service-role/server-side tables; the absence of policies is not by itself evidence of public exposure when client roles have no table privileges.
- `public.zurvan_special_ranks` had no RLS policies but did have broad table grants to `anon` and `authenticated`. RLS currently denies row access because no policies exist, but the grants are unnecessarily broad. Revoke client-role table privileges unless a reviewed client-side access path is required.
- `public.zurvan_celebration_schedules` has four RLS policies and client grants. Its policy expressions still require a dedicated owner/role review before this table can be marked accepted.

Do not add blanket `auth.uid()` policies to the service-only tables. That could expose internal account, license, payment, device, collaboration, and audit records.

### SECURITY DEFINER function

Supabase Security Advisor reports that `public.zurvan_is_creator()` is SECURITY DEFINER and executable by `authenticated`. Its body checks the active creator role in `public.zurvan_accounts` and pins an empty `search_path`. The function is also referenced by all four RLS policies on `zurvan_celebration_schedules` (creator delete/insert/update and owner-or-creator select), so authenticated execution is currently required for policy evaluation. Do **not** revoke its execute grant without first migrating the policies and function together. The current warning is an exposure/design warning, not proof that the function is unused. A future hardening option is to move it to a non-exposed schema and update the policies while preserving authenticated policy execution.

### Auth setting

Leaked-password protection is disabled in Supabase Auth. This is a dashboard/auth-provider setting and was not changed. Enable it after the product owner approves the external Auth setting change.

## Device trial endpoint review

The public `zurvan-device-trial-clock` endpoint previously accepted a caller-supplied `previous_expiry` and forwarded it to a service-role RPC that could persist the minimum expiry for an arbitrary fingerprint. That permitted an unauthenticated caller who knew a fingerprint to shorten that device's trial, and arbitrary fingerprints could create persistent rows.

Repository source has now been hardened:

1. The endpoint first checks whether the fingerprint is already registered in `zurvan_trial_devices`.
2. Unknown fingerprints receive a non-persistent `not_started` response and cannot create clock rows.
3. Caller-supplied `previous_expiry` is ignored; the endpoint passes null to the RPC, so clients cannot shorten another device's stored expiry.
4. The authenticated account trial-start flow remains responsible for registering a device and claiming its trial.
5. Android handles the non-persistent first-run response and only retains a server expiry when one is returned.

This is a source change only. It is not deployed to Supabase in this pass, so the live endpoint remains on its previously deployed version until an explicitly approved deployment is performed. Device fingerprints remain pseudonymous identifiers, not hardware attestation.

## Remaining security gates

- Review and, if approved, revoke unnecessary grants on `zurvan_special_ranks`.
- Inspect all four `zurvan_celebration_schedules` policies with table ownership and application access requirements.
- If reducing exposed RPC surface, migrate `zurvan_is_creator()` to a non-exposed schema and update all four RLS policies atomically; preserve its required execution for policy evaluation.
- Enable leaked-password protection in the Auth dashboard after approval.
- Deploy and test the hardened device-trial endpoint and verify account/device trial edge cases, concurrency, reinstall, clock rollback and account switching.
- Run the full Security Advisor again after approved production changes.

No security warning is declared fixed in production by this source-only review.
