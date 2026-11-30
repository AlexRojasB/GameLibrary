# Installed PWA update experience — investigation report

Date: 2026-11-26 UTC. Branch: `feature/pwa-update-experience`.
Base: freshly fetched `origin/dev`
**`4d9a3c3f194e046e797af49aaac36ca09930afac`** (merged password icon PR #25).
Status: **diagnosis only; no production fix; local and uncommitted**.

## Outcome / decision

**Reproduced an explanatory mechanism, not an Angular defect:** with the current
production configuration, a new controlled document can initially receive cached
shell A, install B in the background, remain on A after B is ready, and display B
on the next explicit navigation/reload. This reproduces the visible sequence
reported by QA in desktop and mobile-emulated Chromium without stale HTTP data,
a broken service worker, authentication changes or a hosting change.

**The specific installed-device cause is not established.** A resumed document,
a new navigation before update readiness, worker restart after suspension, failed
download, HTTP cache/proxy behavior or a different installed origin cannot be
distinguished retrospectively from “opened old, refreshed new.” No device trace
or client-version assignment was supplied. Current server responses are not proof
of what that device received earlier.

Following the owner's conditional-implementation instruction, **stop at diagnosis
and recommended options**, rather than add a speculative production workaround.
There is no new update service/banner/reload action, registration strategy change,
cache policy change, manifest change, dependency or production component change.
The local reproduction script is diagnostic verification, not shipped behavior.

## Preservation / source inspection

Created separate worktree:
`/Users/mac/Documents/Projects/GameLibrary-PWA-Update-Experience-2026-11-26`.
Private before/after fingerprints cover the password-icon checkout, preceding
navigation checkout and experimental `release/qa-5e06c25-without-gl08` checkout.
All three branches/HEADs and **32 experimental changed/untracked paths, including
the QA release report**, remain unchanged. No stashing, reset, cleanup, experiment
copying, commit or push.

Product/Domain/Architecture and AGENTS.md are unchanged from the previously read
approved base. Reviewed Feature 008 PWA/static-cache scope, current startup,
shell/router, recovery pre-bootstrap handoff, draft/dialog state and Picker online
sequencing. No domain invariant or architecture document is changed.

## Confirmed configuration and lifecycle

| Area | Finding |
| --- | --- |
| `src/frontend/angular.json` | Default production build optimizes/hashes bundles and generates the worker from `ngsw-config.json`. Ordinary dev serve and existing E2E are not valid production-worker reproduction environments. |
| `scripts/build-qa.mjs` | QA invokes `ng build --configuration production,qa`; QA is not accidentally omitting the production worker. Public config is allowlisted; no build-time Git version UI exists. |
| `src/app/app.config.ts` | Registers `ngsw-worker.js` only outside dev mode, using `registerWhenStable:30000`. This is a registration-stability/maximum-delay policy, **not** a 30-second update-polling interval. |
| `ngsw-config.json` | Prefetches index/root JS/CSS/manifest; additional static assets lazy-install/prefetch-update. No dataGroups or external URL resource groups. Generated navigation strategy is **performance**, i.e. cached application shell. No configured applicationMaxAge. |
| `manifest.webmanifest` | `display: standalone`, `scope: ./`, `start_url: ./`. Installing does not add an application update prompt or change Angular's version assignment. Actual installed origin/URL still needs device evidence. |
| App/startup/resume | No `SwUpdate`, `versionUpdates`, `checkForUpdate`, update acceptance/deferral UI or app-wide resume handler exists. The Steam feature's route-specific resume hooks are not application update handling; untouched. |
| Angular 22.2.1 worker source | Schedules checks on initialization and **document navigation**, downloads a complete version and retains client/version assignments. A new ready version does not rewrite live JS/DOM. Angular SPA route changes and returning to an existing document are not equivalent to a new document navigation. |

The locked worker's `handleFetch()` schedules an idle update check for navigation;
`assignVersion()` uses the latest **already-ready** version for a new client or
navigation. `VERSION_READY` is a notification; it is not an instruction that the
application has implemented. Failure can retain an existing version/degrade worker
state; a failed check does not establish readiness. Do not interpret all
`checkForUpdate() === false` results as “already current.”

Relevant installed sources examined:
`node_modules/@angular/service-worker/ngsw-worker.js` (`handleFetch`, `initialize`,
`assignVersion`, `checkForUpdate`, notifications) and `ngsw-config.js` (default
navigation strategy/generation). These dependencies were not modified.

## Hosting / cache evidence — current, not historical

`src/frontend/vercel.json` uses `npm run build:qa`, output
`dist/game-library/browser`, extensionless SPA fallback to `/index.html`, disabled
Git auto-deploy and **`Cache-Control: public, max-age=0, must-revalidate`** globally.
The checked-in QA project plans agree with the build/output choices.

At **2026-11-26 22:06:10–11 UTC**, made only four unauthenticated, query-free static
reads of the existing stable origin **`https://game-library-qa-web.vercel.app`**:
HEAD `/`, HEAD `/index.html`, GET `/ngsw.json`, HEAD `/ngsw-worker.js`. No browser,
account, cookie, credential, callback query, API mutation or settings operation.

- All four returned **200**, expected HTML/JSON/JS MIME types and the same
  `public, max-age=0, must-revalidate` policy. No long-lived browser freshness was
  advertised. There is no evidence here requiring cache-policy changes.
- Vercel reported `x-vercel-cache: HIT`, with Age approximately 22,418–22,448s.
  **HIT/Age alone does not prove obsolete content.** CDN residency is distinct from
  browser freshness and Angular's versioned CacheStorage. Internal CDN policy and
  historical rollout/cache responses are not fully observable from these headers.
- Current manifest: `navigationRequestStrategy: performance`, zero data groups,
  main asset **`/main-AKNVNO2N.js`**, matching the original QA release receipt's main
  asset name. The receipt is historical source provenance, not a new deployment
  verification or proof of the installed device's cache contents.
- Served manifest raw SHA-256:
  **`3f20578443aa680889d805b1758e00043a5bbf71cc5ccfe3fcdfb4c7fa669dc4`**.
  Angular manifest/version hash (SHA-1 of compact JSON.stringify-equivalent data):
  **`b7e136161b515d54011a6734c4e40c9695495a93`**.
  Timestamp **1795708053113**. Neither hash is a Git SHA.

HTTP revalidation cannot replace the JS/DOM of an already-running document or
override the worker's intentional versioned shell response. Conversely, local
proof of this behavior does not exclude an HTTP/alias issue during the QA event.
No remote cache purge, configuration inspection requiring credentials, deployment,
promotion or QA/Supabase mutation was performed.

## Local two-version experiment — actual results

New file: **`src/frontend/scripts/investigate-pwa-update.mjs`**.
Uses the existing locked Playwright/Angular packages and a production+qa build
with **synthetic** public settings only. E2E auth is **off**, production mode/real
worker is **on**; the login form boots normally without a real login. There is no
API/server/database/provider process. External browser requests are aborted and
Chromium DNS is restricted to loopback; the generated SDK URL is synthetic.

One compiled production build is copied into two isolated fixture directories.
Only the **output index title** differs (`GameLibrary local PWA A` / `B`); Angular's
own manifest generator then computes valid manifests and index hashes. Source
HTML/components and application JS are identical. This isolates shell-version
behavior, **not** different application-code migrations or lazy-chunk compatibility.

Recorded local identities (fresh runs generate fresh manifest hashes):

| Fixture | Visible title | Angular version hash |
| --- | --- | --- |
| A | `GameLibrary local PWA A` | `edf987fa2254995a4855bef849d19b8793d145e9` |
| B | `GameLibrary local PWA B` | `3244017b439e8da7289b86ec09dec2affcf25354` |

The loopback server atomically switches directories, sends the committed hosting
headers, implements the extensionless SPA fallback and can fail manifest/index
requests deliberately. Browser contexts, registrations and caches are isolated;
none of the user's browser/PWA data is cleared/unregistered. The server tracks
request paths/version identity for assertions; the evidence records the resulting
observations and manifest hashes. APIRequestContext directly reading B is the
no-worker network control; it cannot prove Vercel's edge behavior.

**6/6 scenario groups PASS**: three on desktop, three using Pixel 7 emulation:

1. **Warm A:** after initial A check settles, server switches to B. Synthetic
   visibilitychange/pageshow events do not initiate a manifest request in a bounded
   **2.5-second** observation. A remains. An explicitly identified **diagnostic**
   worker CHECK_FOR_UPDATES (the protocol used by SwUpdate) installs B and emits
   VERSION_READY. A and a synthetic unsaved password remain unchanged; no update
   UI exists. A deliberate test reload then displays B.
2. **New controlled document:** keep an A tab/worker alive and open another
   document after server switches to B. Its navigation response is confirmed
   **fromServiceWorker**, displays A, and downloads B without a diagnostic check.
   After VERSION_READY it still displays A. Explicit reload displays B; the
   separate old tab still displays A. Direct network reads return B under the
   revalidation header. This is the closest reproduced analogue of QA's sequence.
3. **Failure/recovery:** simulated 503 manifest response retains A; simulated
   failure downloading B's index emits VERSION_INSTALLATION_FAILED and retains A.
   Restore the server, explicitly check, then reload: B appears. No forced reload,
   cache clear, unregister or session mutation is needed.

Important limitations: synthetic resume events are **not** an OS suspend/wake or
installed-PWA launch; the bounded quiet window is not an indefinite guarantee.
Keeping the worker alive is not a cold-process restart. Playwright reload is not
a verified mobile pull gesture. No physical device, installed shell, Safari/iOS,
WebAPK, BFCache restoration, offline OS restart or actual deployment was exercised.
Diagnostic check/reload actions are test controls, not new application behavior.
App-specific acceptance/deferral UI therefore has no new coverage claim.

Private local receipts:
`/private/var/folders/fd/h4rhj_wn5_71qy5q79xm8r_m0000gn/T/opencode/pwa-update-experience-20261126/`
contains `production-lifecycle/evidence.json`, the two retained output fixtures,
`qa-static-read-only.json`, and `preservation-before.json`. No real secrets or
user input were used; build outputs/node_modules/receipts are not Git changes.

## Recommended options / boundaries for review

1. **Recommended next: run the installed-device matrix in
   [installed-pwa-manual-test.md](installed-pwa-manual-test.md)** during the next
   separately authorized release. Capture exact installed origin, old/new
   source+manifest+bundle identities and warm/cold behavior before assigning cause.
   This may establish that normal lifecycle, not a worker defect, explains QA.
2. If the cause is confirmed as missing timely detection/communication, add a
   small Angular `SwUpdate` observer: subscribe early to version events, check
   after app stability and on genuine visible/resume/online transitions, dedupe
   concurrent checks and bound/throttle repeats. React only to VERSION_READY for
   a ready offer; handle check failure, installation failure and unrecoverable
   state without automatic reload. Readiness notifications alone must not save,
   navigate, cancel requests or alter sessions. A detection-only informational
   notice can precede any reload integration if safer.
3. Before offering a working **Update / Later** action, explicitly define/test the
   safe acceptance boundary for dirty forms, open dialogs, uploads/log writes,
   Picker queues, and auth/recovery/provider-return routes. Current drafts and
   pending work are feature-local; `PickerRoundService` intentionally continues
   acknowledged work across route changes. Merely seeing Home, or asking a generic
   confirmation, does **not** prove reload safety. A shared safety gate would need
   an explicit bounded design, not a silently introduced global dirty-state layer.
   Do not call activateUpdate on a live app and risk mixing lazy chunks. Prefer
   a user-authorized clean document navigation only after a safe point, never
   replaying credential-bearing or scrubbed one-shot callback state.

Not recommended/evidenced: force a reload on foreground/version-ready, switch all
navigation to network-first as a freshness shortcut, change registration timing
without measurement, purge caches, unregister/reinstall, disable the worker,
or change SDK session persistence. Each can conceal the cause or break drafts,
callbacks, offline shell consistency or active work.

## Validation / commands

| Verification | Actual result |
| --- | --- |
| Real production-worker lifecycle | **6/6 scenario groups PASS**, desktop/mobile |
| Affected auth/guards/recovery/navigation/shell frontend tests | **151 PASS / 12 files** |
| Existing QA build/hosting/static-cache configuration tests | **18/18 PASS** |
| Synthetic production+qa build used in experiment | **PASS**, 695.63 kB initial / 166.67 kB estimated transfer |
| Ordinary production build | **PASS**, 695.52 kB initial / 166.56 kB estimated transfer |
| Application/template lint | **PASS** |
| Explicit investigation-script ESLint and Node syntax | **PASS** |
| Configured app/spec TypeScript checks | **PASS** |
| Scope/whitespace/preservation checks | **PASS** |

Reproduce from `src/frontend` (use only these synthetic public build inputs):

```sh
npm ci
QA_API_BASE_URL=https://api.pwa-local.invalid \
QA_SUPABASE_URL=https://abcdefghijklmnopqrst.supabase.co \
QA_SUPABASE_PUBLISHABLE_KEY=sb_publishable_synthetic-pwa-investigation-only \
  npm run build:qa
node scripts/investigate-pwa-update.mjs --artifacts <private-local-directory>
```

The experiment requires the matching synthetic build **before** execution; an
ordinary `npm run build` afterward overwrites dist with the normal placeholder
environment, which builds but cannot boot a configured Supabase client. That is
not an update failure. Browser binaries must already be installed for the locked
Playwright version. The script never runs npm install or starts backend services.

Additional completed validation:

```sh
npm test -- --watch=false \
  --include='src/app/features/auth/**/*.spec.ts' \
  --include='src/app/core/auth/**/*.spec.ts' \
  --include='src/app/core/navigation/back-navigation.spec.ts' \
  --include='src/app/app.spec.ts'
npm run test:qa-config
npm run build
npm run lint
npx eslint scripts/investigate-pwa-update.mjs \
  --rule 'no-unused-vars:error' --rule 'no-unreachable:error'
node --check scripts/investigate-pwa-update.mjs
npx tsc --noEmit -p tsconfig.app.json
npx tsc --noEmit -p tsconfig.spec.json
git diff --check
```

Existing Picker SCSS warning remains **4.13 kB vs 4.00 kB, 130 bytes over**;
existing Vite CommonJS/native-loader and Vitest poolOptions warnings remain.
No warning suppression, budget change or dependency update. The new `.mjs`
diagnostic is syntax-checked/linted/executed, not claimed as part of TypeScript's
app/spec projects. No backend suite or standard CI run was started.

## Handoff

Four new scoped files only: this report, the adjacent investigation spec/manual
matrix, and the diagnostic script. All remain **local, unstaged and uncommitted**.
No production fix or release-ready update experience is claimed. No push, PR,
deployment, QA/Supabase setting change, real recovery email, Steam change or
unrelated refactor. Physical installed-device investigation and a reviewed safe
update-action design remain pending. **Stopped for review.**

## Publication — 2026-11-30 UTC

The owner approved publishing this investigation as a documentation-and-diagnostic
PR targeting **dev**. Fresh `origin/dev` is still
**`4d9a3c3f194e046e797af49aaac36ca09930afac`**, the base recorded above. The PR
contains exactly the four files listed under Handoff, copied unchanged from the
local worktree; only this section was added. No production source, configuration,
dependency, workflow, hosting or schema file changes. The earlier "local, unstaged
and uncommitted" statements describe the state at the end of the 2026-11-26
investigation.

Publication checks: `node --check scripts/investigate-pwa-update.mjs` **PASS** and
`git diff --check` **PASS**. The experiment itself, frontend tests, build, lint and
type checks were not re-run for publication; the results above are from
2026-11-26 against the same base and unchanged sources. The standard CI run on the
PR is the publication gate. Not merged or deployed; installed-device validation
remains pending.
