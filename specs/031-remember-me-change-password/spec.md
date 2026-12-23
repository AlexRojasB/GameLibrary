# GL-06 / GL-08 — Remember me, remember email and change password

> **Superseded in part by [spec 038](../038-neon-auth-and-covers/spec.md) (2026-12-23):** session storage, "Keep me signed in" and password length now follow spec 038.

Status: implementation for review on a branch targeting dev. GL-06 (keep session)
and the missing half of GL-08 (change password while signed in). Password reset
(spec 021) and show/hide (specs 020/024) are unchanged.

## GL-06 — two distinct behaviors on Sign in

- **Keep me signed in** (checked by default = previous behavior). Chooses where the
  Supabase SDK persists its session via a storage adapter on the normal Auth client:
  - checked: `localStorage`; survives closing the browser or installed PWA;
  - unchecked: this tab's `sessionStorage`; survives reload, discarded when the
    tab/window/PWA is closed. No copy is left in the other store.
  The preference (`game-library-remember-session`) is device-local, set before the
  SDK writes the new session. The SDK still owns refresh (`autoRefreshToken`),
  rotation and revocation; no custom token handling, no password storage.
- **Remember my account** (unchecked by default). Only the email
  (`game-library-remembered-email`) is stored to prefill Sign in. It is not a
  credential, survives Log out, is saved only after a successful sign-in and is
  removed as soon as the user unchecks the box.
- The recovery client (spec 021) keeps its own isolated storage and is not affected.

### Renewal / revocation review (no config change)

- Access tokens are short-lived JWTs refreshed by the SDK with rotating refresh
  tokens; the API validates each JWT. Unchanged.
- Log out keeps the SDK default `signOut()` = **global** scope: it revokes the
  user's refresh tokens on all devices. Already-issued access JWTs stay valid until
  they expire (Supabase JWT expiry setting). Unchanged, documented.
- A non-remembered session is not revoked server-side when the tab closes; only the
  local copy is discarded and its refresh token expires/is revoked on next global
  sign-out or password change.
- Known limit: Supabase broadcasts sign-in/refresh between open tabs of the same
  origin, so another tab already open may receive a non-remembered session in
  memory until it is reloaded/closed.

## GL-08 — change password while signed in

- New authenticated route `/account` (opened from the email in the app header):
  current password, new password, confirmation; each with the existing Show/Hide
  control, all hidden initially.
- Client validation: required, new ≥ 6 characters, confirmation matches, new ≠
  current. Backend (Supabase) validation remains authoritative.
- Flow: re-authenticate the same account with `signInWithPassword(email, current)`
  (wrong password → "Current password is incorrect."; a different user id aborts),
  then `updateUser({ password, current_password })`, then
  `signOut({ scope: 'others' })` to revoke other devices. If that last step fails the
  password change is still reported, with a note to log out elsewhere manually.
  Re-authentication also satisfies Supabase "Secure password change" recency.
- Provider errors are mapped to safe messages (same password, weak password,
  reauthentication needed, rate limit, network). Duplicate submissions blocked.
  Form cleared on success, on account change and on leaving the page.
- Not available in the local E2E fake-auth mode (shows a safe error).

## Verification

Unit: storage adapter, preference ordering, remembered email, login options,
changePassword service flow and errors, account page validation/success/errors/
duplicate submit. E2E (mocked, desktop + mobile): persistence across new window vs
tab-only, remembered email after Log out, account link and Change password form.
Hosted password update/revocation against real Supabase is not exercised locally.

No backend, schema, migration, dependency or Supabase/QA configuration changes.
