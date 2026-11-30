# Next QA release — installed PWA update investigation

**Pending manual test, not executed; not deployment authorization.** Use only an
owner-approved future QA release and existing test account. Do not deploy a test
build now, change QA settings, reinstall the app, clear storage/caches, unregister
the worker or request a real recovery email. Preserve the QA recovery/privacy
exception and all other release gates. The current task changes no production UI.

## Version pair and evidence required before starting

| Identity | Old A | Proposed new B |
| --- | --- | --- |
| Source | Historical current QA release receipt: **`5e06c2529794186b8d7935ce0606f847d906961a`** | This investigation's clean runtime base: **`4d9a3c3f194e046e797af49aaac36ca09930afac`**; use the actual owner-approved next release SHA if different, not an uncommitted branch name |
| User-visible distinction on Sign in | Show/Hide password **text** | Eye/crossed-eye password control from PR #25, with accessible Show/Hide password actions |
| Bundle | Current QA `/main-AKNVNO2N.js` | Record the actual new `main-*.js` and its hash from the approved artifact; it depends on public QA build inputs |
| Angular manifest hash | Current static QA at 2026-11-26 22:06 UTC: **`b7e136161b515d54011a6734c4e40c9695495a93`** | **Must be captured from the new approved production artifact** before promotion; no B build/deployment exists in this task |
| Raw ngsw.json SHA-256 | **`3f20578443aa680889d805b1758e00043a5bbf71cc5ccfe3fcdfb4c7fa669dc4`** at the same observation | Capture separately; this is not the Angular manifest hash or Git SHA |

These A identifiers describe the **currently served artifact and historical
receipt**, not proof that the original tester has it installed. Verify the
installed client's actual assignment before the release; if it differs, record
that exact A instead. Likewise, do not label B by Git SHA alone: repeated builds
and differing public environments can produce different manifests/assets. This
matrix cannot be marked complete with B's fingerprints left blank.

For reference only, the local two-title fixture pair was A
`edf987fa2254995a4855bef849d19b8793d145e9` / B
`3244017b439e8da7289b86ec09dec2affcf25354`, titles
`GameLibrary local PWA A/B`. **Never substitute these local hashes for QA B.**

## Setup / privacy-safe capture

1. Record physical device, OS/browser versions, install method, display-mode
   standalone status, network type, exact **origin/path without query/fragment**,
   worker script URL/scope and whether the icon starts the stable origin
   `https://game-library-qa-web.vercel.app/` rather than an immutable deployment URL.
   A release on another hostname cannot update this origin's installation.
2. Before release, open A normally. Verify its rendered control and loaded main
   asset. In remote debugging, record only the current client's assigned worker
   version/hash and readiness state. Do not confuse the latest network manifest
   with the version assigned to that live client. Do not export raw ngsw debug
   output, local/session storage, URLs containing credentials/callback parameters,
   request bodies, tokens, email addresses, HARs or unsanitized console logs.
3. Capture only selected static-response headers/status for `/index.html`,
   `/ngsw.json`, `/ngsw-worker.js`: Cache-Control, Content-Type, Age, ETag,
   Last-Modified, X-Vercel-Cache. Observe worker manifest/asset requests and sanitized
   version-event **types/hashes** if available. Do not manually call checkForUpdate,
   activateUpdate, reload, or change DevTools “Update on reload”/“Bypass for network”
   while capturing the natural lifecycle; each would alter the experiment.
4. Prefer separate existing A installations/devices for the warm and cold cases;
   both must be on A **before the same approved B release**. If only one device is
   available, a complete second A→B trial needs another separately approved
   release pair. Do not silently reset QA or claim B→B is a second update test.

## Matrix to perform around that one approved release

### 1. Warm/background resume, unsaved input

- In installed A, open an Add/Edit dialog with a synthetic unsaved name
  `PWA update draft — do not save`. Do not persist it. Note the current screen and
  draft. Background the app without force-stopping it; keep it available for resume.
- After B is healthy/published through the normal separately approved process,
  reopen via the installed icon. **Do not pull-to-refresh initially.** Record
  whether this is the same document, whether A or B renders, manifest/asset requests,
  ready/failure events and observations at resume/5s/30s/60s. These are observation
  windows, not a freshness SLA. Inspect without submitting the draft.
- There must be **no automatic reload, loss of draft, extra mutation or sign-out**.
  In today's implementation there is no update prompt; seeing A is not by itself
  failure of the worker. A future prompt must allow deferral without changing input
  or active work. Do not press an update action while a draft is pending.
- Finish or explicitly cancel the draft yourself at a safe point before any
  deliberate refresh. Record whether B was already ready; perform **one** actual
  pull-to-refresh, then record loaded asset/client version. If it still shows A,
  wait for download/readiness and record the next deliberate refresh separately.
  Do not describe two refreshes as one or use repeated refreshes to hide a failure.

### 2. Cold installed launch

- On the second A installation, fully terminate the installed app process before
  B is released; do not clear app data. After release launch the same icon/origin.
- Record initial A/B, registration/controller state, manifest fetch and ready time.
  Worker/process restart may schedule a check differently from warm resume. Do not
  infer that the OS killed the worker merely because the app window was closed.
- Once safe and after capturing natural behavior, perform one deliberate refresh
  and record exactly when B becomes visible. Compare with the warm case and with a
  fresh normal-browser tab, noting each tab can have a separate version assignment.

### 3. Active Picker protection (separate A installation/trial as needed)

- Before backgrounding A, capture a current round's mode, proposal, visible history,
  shown IDs and filter context using non-sensitive test data. Do not reset/draw just
  to test updating. Resume after B publication and inspect without accepting a
  reload. The app must not automatically navigate, redraw, select, reset, clear or
  mutate the round on detection/readiness/deferral.
- Any future explicit update action must wait for a safe boundary with no pending
  round operation. After acceptance, the existing backend-authoritative current
  round should recover unchanged, with the normal fresh eligibility checks. A
  reload during a queued request must not be used as the safety mechanism.

### 4. Unavailable network / recovery

- Use device airplane mode on an A installation around the same release (or a
  separately authorized later pair). Resume and record cached-shell behavior; no
  automatic reload or false “update ready/current” claim. Do not enqueue mutations.
- Reconnect. Observe whether/when a check/download happens and whether B becomes
  ready; distinguish no new version, check failure and installation failure. After
  safe user action, verify B and that the normal session remains intact.
- Do not simulate asset failure by changing QA files, firewall, redirects or
  provider settings. Manifest/asset 503 failures are covered by the local harness.

## If an Update / Later UI is implemented in a subsequent approved task

Verify an early event subscription plus startup/resume checks, disabled-worker
behavior, duplicate/concurrent checks, readiness before offer, repeated/multiple
version events, deferral, safe explicit acceptance and failure/retry without auto
reload. Exercise keyboard/screen-reader action names, focus, nonmodal notification,
mobile target and accessibility without stealing focus from an active editor.

Acceptance must refuse/defer on dirty forms, dialogs, pending uploads/log writes,
Picker queues and auth/recovery/provider-return screens. Never replay one-shot
callbacks or reset/alter session persistence. Verify callback paths using local
mocked tests first; real recovery/email/hosted callback checks remain under their
own authorization/privacy gates. **No such update UI or safety gate is delivered
by this investigation**, so these acceptance/deferral checks remain future work.

## Diagnosis decision / recording result

- **Same live A + no check:** supports resume without app-level detection; capture
  lifecycle/worker restart evidence before attributing it to registration timing.
- **Navigation serves A, downloads B, ready event, refresh serves B:** matches the
  confirmed normal performance/cached-shell lifecycle. Not an Angular defect.
- **Worker gets A's manifest after B is verified on the same stable origin:**
  investigate actual alias/artifact/cache/request headers. HIT/Age alone is not proof.
- **VERSION_INSTALLATION_FAILED / manifest failure:** investigate missing assets,
  hash mismatch, interrupted download, connectivity or deployment routing; do not
  purge caches or force activation as repair.
- **Different installed origin/scope:** establish which release actually serves it;
  same product name/icon does not imply same origin.

Attach sanitized source/deployment/manifest identities, initial/reload results,
ready/failure timing, device/lifecycle observations, draft/round/session outcomes
and limitations to the next release receipt. Leave unobserved cells pending.
Only then choose a narrowly justified implementation; this document does not
authorize deployment, promotion, settings changes or a forced reload policy.
