# Installed PWA update experience — investigation

Status: owner-requested **local investigation**, 2026-11-26; not a release or
architecture approval. Branch `feature/pwa-update-experience` is based on freshly
fetched `origin/dev` **`4d9a3c3f194e046e797af49aaac36ca09930afac`** (merged PR #25).

## Question and authority

QA reported an installed mobile PWA showing the preceding version after a new
deployment, with manual pull-to-refresh revealing the update. The device/browser,
installed origin, assigned worker version, warm/cold launch, download readiness
and response headers at that time were not captured. Do not assume a worker bug.

Inspect production build/registration, version lifecycle, startup/resume and
frontend hosting/cache rules. Reproduce with two distinguishable local production
shell versions where feasible. Separate confirmed local behavior and current
read-only hosting evidence from hypotheses about the historical device.

The owner permits a small production fix **only if its cause and justification
are established**. Otherwise stop with diagnosis/options. No speculative reload,
cache-clearing or architectural workaround. Any future design must preserve
drafts, in-flight work, Picker rounds and ordinary/recovery authentication; no
automatic reload, callback replay, session-persistence change, worker unregister,
general API cache or offline synchronization.

## This delivery / acceptance

- A local production-worker experiment using the locked Angular/Playwright
  dependencies, synthetic public configuration, isolated browser contexts and a
  loopback static host. No real account, hosted provider or backend needed.
- Two output-only shell markers and Angular-generated version manifests. Verify
  the unchanged worker's background detection, retaining the existing document,
  deliberate reload, manifest/asset failure and subsequent successful recovery.
  Desktop and emulated mobile are not an installed-device certification.
- Inspect committed hosting configuration; unauthenticated, query-free static
  HTTP reads may check effective headers without changing QA.
- If the installed-device cause remains unresolved, **do not add production update
  behavior**. Record the explanatory mechanism, evidence limits and recommended
  detection/notification/safe-reload design in `implementation-report.md`.
- Document the exact old/new candidate identities, necessary runtime fingerprints
  and installed-device procedure in `installed-pwa-manual-test.md`. Unknown future
  build hashes must be recorded at release time, not invented or equated to Git SHA.
- Run the experiment, affected frontend/config tests, production build, lint,
  script syntax checks and configured app/spec type checks. Report actual results.

Preserve the experimental QA checkout/report and previous feature checkouts. Keep
all work local, unstaged and uncommitted. No push, PR, deployment, QA/Supabase
setting change, real recovery email or Steam change. Stop for review.
