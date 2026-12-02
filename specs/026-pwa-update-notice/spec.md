# 026 — PWA "new version available" notice

Status: **Implemented** (owner chose Update/Later; implemented 2026-12-02). Builds on the Feature 025
investigation (`specs/025-pwa-update-experience/`) and the QA observation of
2026-11-30. Decision chosen by the owner: a notice with **Update** and **Later**
buttons; the app never reloads on its own.

## Problem

After a QA deploy, the installed PWA opens the cached version A while it downloads
B in the background. B only appears on the next launch. Observed on 2026-11-30
(A `main-AKNVNO2N.js` → B `main-BIV7DXDS.js`): the first open showed A, and after
about a minute plus a reopen it showed B. This is the normal Angular service-worker
lifecycle, not a defect, but the user has no signal that a new version is waiting.

## Behavior

1. **Detection.** Use Angular `SwUpdate` (already shipped; no new dependency).
   Subscribe early to `versionUpdates`. Check with `checkForUpdate()`:
   - after the app becomes stable (initial check, after service-worker registration);
   - when the document becomes visible again (`visibilitychange` → visible), or on
     `online`;
   - at most once every 15 minutes (throttle), deduplicating concurrent checks.
   Disabled when `SwUpdate.isEnabled` is false (dev serve, unit tests, E2E dev server).
2. **Notice.** Only on `VERSION_READY`, show a small, non-blocking notice:
   "Hay una versión nueva" / "A new version is available", with **Update** and
   **Later**. Use `role="status"` with polite live-region semantics, keyboard reachable,
   44px targets, and no layout shift over primary navigation. Wording in the app's
   current language.
   - `VERSION_DETECTED` may show an optional subtle "Updating…" hint. No buttons.
   - `VERSION_INSTALLATION_FAILED` and failed checks: no notice, no error toast.
     Retry on the next trigger.
   - `unrecoverable` (`SwUpdate.unrecoverable`): show the same notice with an
     explanatory line; Update performs a clean reload.
3. **Later.** Hides the notice for the current document only. It reappears on the
   next visible/resume check if B is still pending; a reopen applies B anyway.
4. **Update.** Performs a clean full-document navigation (`location.reload()`) to
   the current safe in-app URL. Do **not** call `activateUpdate()` on the live app
   (risk of mixing lazy chunks), and do not unregister the worker or clear caches.
5. **Safe-point gate.** Update is offered (enabled) only when reloading cannot lose
   work or replay sensitive state:
   - not on password recovery routes (`/forgot-password`, `/reset-password`) or
     while a recovery callback is being processed;
   - not during the Steam link return/confirmation flow;
   - no open add/edit dialog with unsaved changes, and no save, log or upload request
     in flight;
   - Picker: allowed. Rounds are already persisted server-side (Feature 015), so a
     reload recovers them.
   When not safe, the notice stays visible with Update disabled and a short hint
   ("Termina lo que estás haciendo para actualizar"). It never forces anything.
   Implement the gate as a small explicit service that features opt into
   (dirty-form/in-flight signals), not a global hidden dirty-state layer.
6. **Auth.** The session is untouched: a reload restores it via the existing
   `getSession()` path. Never reload onto a URL with callback/query parameters.

## Out of scope

Automatic reload, background sync/offline data, push notifications, changes to
`ngsw-config.json`, registration strategy, caching headers or Vercel config,
version numbers or a changelog UI.

## Acceptance / verification

- Unit tests for the update service (fake `SwUpdate`): check triggers, throttle and
  dedupe, only `VERSION_READY` shows the notice, failure paths silent, Later/Update
  behavior, safe-gate states.
- Component tests for the notice: accessibility name, focus order, disabled state
  and hint.
- Production-worker E2E, extending `scripts/investigate-pwa-update.mjs` patterns
  (A/B fixtures on loopback): B ready → notice appears while A is displayed; Update
  → B; Later → stays on A; unsaved synthetic form → Update disabled.
- Desktop and Pixel-7 emulation; installed-device check on the next QA release
  (note: emulation is not physical-device validation).
- Existing frontend tests, lint, build, budgets and configured type checks pass. No
  new dependency.

## Implementation notes (2026-12-02)

- `core/update/app-update.ts`: `AppUpdate` (checks on stable, on visible/online, 15-minute
  throttle, dedupe; notice only on `VERSION_READY` or `unrecoverable`). Loaded lazily from
  `app.config.ts` to stay within the initial bundle budget.
- `core/update/update-safety.ts`: `UpdateSafety` gate (recovery routes, Steam return URL,
  in-flight non-GET requests via `updateWritesInterceptor`, opt-in `hold()`/`trackForm()`).
  Opted in: video game, board game, platform and Play Log forms, cover drafts/uploads and the
  Steam link flow.
- `core/update/update-notice.ts`: the notice (deferred on idle). Wording is English, the app's
  current language.
- Production-worker check: `scripts/verify-pwa-update-notice.mjs` (desktop + Pixel 7
  emulation: Update → B, Later stays on A, unsafe route → Update disabled with hint).
  Emulation is not physical-device validation; check the installed PWA on the next QA release.
