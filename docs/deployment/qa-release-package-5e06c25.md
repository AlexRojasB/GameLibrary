# First accumulated-feature QA release package — 5e06c25

**2026-11-26 UTC · ORIGINAL CANDIDATE DEPLOYED TO QA WITH EXPLICIT QA-ONLY RISK ACCEPTANCE.**
Backend and frontend now use original `5e06c2529794186b8d7935ce0606f847d906961a`.
Three migrations and the two limited grants are applied; focused non-recovery
hosted smoke passed. **GL-08 is deployed but not operationally validated.**
Provider privacy is not certified; real recovery and installed-PWA checks remain
pending. The experimental release branch is preserved, not deployed.
The latest owner instruction explicitly accepts public QA/recovery exposure and
possible sensitive callback retention in provider-native logs for this deployment
only. This supersedes the earlier QA pre-exposure hold, not the privacy findings.
Only original `5e06c2529794186b8d7935ce0606f847d906961a` is authorized, including
GL-08; the experimental working-tree boundary is preserved and excluded. See the
final execution receipt for actual remote outcomes. No recovery email/link is allowed.

Historical state before the latest authorization:
The owner authorized this exact candidate's QA rollout, then required recovery to
remain inaccessible until its privacy gate is satisfied, using an existing verified
control only. That isolation could not be verified; see the execution receipt below.
No deployment, migration/grant, remote configuration, email, Steam operation, Git
publication or CI rerun was performed. The reviewed plan below is retained, not executed.
Recovery privacy investigation: **BLOCKED / provider behavior unresolved**; see the
privacy section for evidence and the next operator action. The rollout remains held.
Latest local preparation: **release branch prepared, uncommitted; rollout BLOCKED**.
The owner subsequently authorized the narrow startup rejection boundary; see the
final section. Earlier stop receipts remain historical, not the current local state.

## Candidate, CI and QA baseline

Fetched `origin/dev` without checkout/reset or changing existing files:

- **Candidate:** `5e06c2529794186b8d7935ce0606f847d906961a` (merge PR #23).
- **Tree:** `ba7b81cf451ee4f3df5af8802be063f5f961da49`. Freeze this SHA, not moving dev.
- **Exact-SHA CI:** [45751444936](https://github.com/AlexRojasB/GameLibrary/actions/runs/45751444936),
  automatic push run, **attempt 1, SUCCESS**, observed without rerunning.

| Required check | Result on candidate |
| --- | --- |
| backend | PASS; 353 Core tests, build/publish verification |
| frontend | PASS; 647 tests/44 files, QA-config tests, lint/production build |
| postgres | PASS; 336 affected regressions, then all 1,384 integration tests |
| e2e | PASS; 40 desktop +40 mobile, no failures/flakiness/retries reported |
| native-runtime | PASS |

| Currently deployed QA | Read-only evidence / confidence |
| --- | --- |
| Backend **`1433cc5990b52839c28856061365b33b38d16419` verified** | Railway CLI active deployment `f7b02c2f-f4b4-4b57-aa81-1377c5f294e1`, SUCCESS/RUNNING; `meta.cliMessage` contains full source SHA, corroborated by frozen-source receipt. Image `sha256:00def45e2507f8c8db493451387cef39dc9824991e2dbfcba3c659969ce6952e`. One replica, no staged changes or Git/image auto-deploy source. |
| Frontend **source SHA unknown from current provider evidence** | Stable alias resolves to READY `dpl_HECWF8QDKKsTnY85rEs16ANfrvxB`; deployment API exposes `meta: {}`, no Git SHA. The existing [rollout receipt](steam-v2-qa-rollout-1433cc5.md) claims `1433cc5990b52839c28856061365b33b38d16419` for this same immutable deployment. Keep that historical claim separate; resolve its source/artifact binding or explicitly accept the uncertainty at review. |

The deployment README's older `29ba0d9` is not the current backend baseline.
Current committed checkout equals candidate source (`git diff HEAD origin/dev`
empty); unrelated untracked QA files are excluded. No branch/worktree was changed.

**Reuse existing targets, never create replacements:**

| Service | Exact target |
| --- | --- |
| Railway | Project `98f96e6c-071e-4732-a067-26523989607f`, environment `0bd20cd5-1cd4-437c-9e66-8881f7983804`, service `a71ae868-726b-4f7a-8910-09c1887140c1`; `https://game-library-qa-api-qa.up.railway.app` |
| Vercel | Project `prj_gBLe18G6bC37dxQWiJk4pjDrSrzK`, team `team_06vOR8VzjmIVJfhtgodwg1wL`; `https://game-library-qa-web.vercel.app` |
| Neon | Project `super-fire-30188358`, branch `br-muddy-base-be5m73fj`, compute `ep-wispy-cherry-beqkq4cc`, database `neondb`; direct primary `ep-wispy-cherry-beqkq4cc.c-9.us-east-2.aws.neon.tech` |

Vercel target `production`, ASP.NET environment Production and Neon's branch named
`production` refer to these **QA-only resources**, not application production.

## Actual included features

Verified backend baseline `1433cc5` → candidate: **133 changed files, nine PRs**.
Frontend *new-since-QA* scope is conditional on the historical frontend binding;
candidate contents themselves are verified by the diff and merged history.

| PR | Actual included scope |
| --- | --- |
| [#15](https://github.com/AlexRojasB/GameLibrary/pull/15), GL-17/27 | Select current Picker proposal; persisted independent VideoGame/BoardGame Currently Playing slots; exclude active games, no automatic status/log/completion changes. |
| [#16](https://github.com/AlexRojasB/GameLibrary/pull/16), GL-16 | Three independent recoverable current rounds: filters/proposal/newest-first history/shown IDs/outcome; All default, active-mode reset only, no archives. |
| [#17](https://github.com/AlexRojasB/GameLibrary/pull/17), GL-17 | Home slot Log Play Time uses existing manual date/duration flow; remove Picker logging; preserve Library logging/Play Log editing. |
| [#18](https://github.com/AlexRojasB/GameLibrary/pull/18), GL-09 | Reversible Library-card manual exclusion, default false; enforce across draws/recovery/stale selection without hiding games. |
| [#19](https://github.com/AlexRojasB/GameLibrary/pull/19), GL-10 | Independently exclude Completed VideoGames; protect stale selection/recovery, BoardGames unaffected. Includes test-only deterministic Steam nonce fixtures, not Steam production changes. |
| [#20](https://github.com/AlexRojasB/GameLibrary/pull/20), GL-15 | Owner-scoped case-insensitive title substring search/Clear/no-results on Manage VideoGames. |
| [#21](https://github.com/AlexRojasB/GameLibrary/pull/21), GL-07 | Accessible hidden-by-default password Show/Hide on Sign in/Create account. |
| [#22](https://github.com/AlexRojasB/GameLibrary/pull/22), GL-08 | Neutral recovery request; isolated SDK PKCE update/cleanup; preserve normal session, early URL scrubbing and single stable outlet. |
| [#23](https://github.com/AlexRojasB/GameLibrary/pull/23), GL-13 | Contextual Back on catalogs/Platforms/Health/mobile Play Log; safe internal fallbacks/browser history; no redundant top-level/desktop controls. |

No new dependencies/provider/native wrapper. Steam production source, QA Dockerfile,
Vercel config and lockfile are unchanged. Uploads stay disabled; this is not Steam
activation, general media/offline functionality or production release approval.

## Database: observed baseline and pending changes

Read-only Neon query: **12 EF history rows**, all ProductVersion `10.0.11`, through
`20261124041656_AddSteamSecureLinkTransactions`; primary `neondb`, PostgreSQL **18.7**,
not in recovery. Both new tables/new exclusion column are absent. Apply in order:

| Exact migration ID | Purpose / compatibility and loss concerns |
| --- | --- |
| `20261125053304_AddCurrentlyPlayingSlots` | Add unique `(id, library_id)` on existing library_entries; currently_playing table, composite PK/type CHECK/same-Library FK/index; deletion cascades. Starts empty, no status/data backfill. Constraint/index creation can lock the existing table. Down loses slots. |
| `20261125151437_AddPickerRounds` | Add picker_rounds with modes/revision/JSONB filters/proposal/outcome/UUID-array history/shown IDs/operation receipt/checks/Library cascade. Starts empty, no import of old volatile rounds. Down destroys recovery state. |
| `20261125190122_AddManualPickerExclusion` | Add library_entries.is_excluded_from_picker, boolean NOT NULL DEFAULT false for existing/new rows. ALTER takes a table lock; no acquisition/status/notes changes. Down loses choices. |

Up is additive, no existing-data deletion. New backend requires all three; pause
writers for DDL. Old API ignores additive schema but not new feature state; no
mixed-version acceptance. Old stateless `/random-picker/pick` remains supported,
but new frontend round APIs require the new backend. Never use Down/reset as repair.

**Grant delta, after explicit approval:** existing `game_library_qa_runtime` needs
only **SELECT, INSERT, UPDATE on public.currently_playing and public.picker_rounds**;
direct DELETE is unnecessary (FK cascades). Observed existing libraries SELECT/
INSERT + UPDATE(id) supports locking; library_entries table UPDATE covers the new
column. Verify effective ACLs; no all-table/default grants, runtime DDL/history
access, new roles, RLS workflow, auth.* or storage.* changes.

Recheck history immediately before apply and after any uncertain failure:

```sh
# Operator-managed PGSERVICE/PGPASSFILE: exact direct QA primary, verified TLS;
# no secret URI/password in arguments, logs or this report.
PGSERVICE=game_library_qa_migration psql -X -v ON_ERROR_STOP=1 -c \
  'SELECT "MigrationId", "ProductVersion" FROM public."__EFMigrationsHistory" ORDER BY "MigrationId";'
```

Post-apply expect exactly **15 known IDs**, valid constraints/indexes/new objects
and preserved existing data. Read-only preflight found **0 cover_uploads rows and
0 non-null games.cover_upload_id**; recheck before restarting with cleanup opt-out.

## Configuration and Steam hold

**Live safe-value Railway evidence:** Production; CORS is the stable QA frontend;
`SteamIntegration__Enabled=true` (existing optional imports, not linking),
`SteamIntegration__SecureLinkingEnabled=false`; existing E2E Auth/SteamIntegration/
CoverUploads/CoverImageSearch flags false; E2E SteamLinking override absent/default
off; uploads false; cleanup opt-out true. Preserve these and existing sealed secrets;
do not copy older plans that proposed Steam entirely off.

**Candidate source:** SteamController's three legacy link routes return constant
410 `STEAM_LINKING_RETIRED`; `SteamSecureLinkRules.BuildReady => false` and
SteamLinkActivation keep v2 disabled even with a true runtime flag. Production
cannot use test readiness. Do not enable, link, import/unlink or alter the owner's link.

**QA recovery operator work — not verified settings:** follow
[GL-08 configuration](../../specs/021-password-reset/supabase-recovery-configuration.md).

- Verify selected QA Auth project **`yqngxhryzklrhhryzzoi`**, not development. Verify
  Site URL `https://game-library-qa-web.vercel.app`; preserve existing signup redirects;
  add/verify exactly **`https://game-library-qa-web.vercel.app/reset-password`**.
  No wildcard previews, arbitrary return URL, invented `/auth/confirm` or production changes.
- Verify email/password enabled, reset template **`{{ .ConfirmationURL }}`**, allowed
  tester recipient/sender/rate headroom on the existing email service. SMTP/template/
  password/secure-change/CAPTCHA settings and actual delivery are **unknown** here.
  No paid SMTP/new service or weakened controls; unsupported CAPTCHA blocks recovery.
- Prior QA receipt reports public signup off and no disposable tester login bindings.
  Arrange two confirmed QA testers privately; do not enable public signup, expose
  credentials, extract signing keys or use a development-scoped MCP as QA evidence.
- Before exposing/testing recovery, verify host/proxy/Auth logs, tracing, analytics,
  replay and retention omit callback queries/passwords/Auth bodies/Authorization.
  Client scrubbing cannot protect the initial edge request. Source no-referrer/SPA
  headers exist; live privacy settings are **not certified**. No raw HAR/token/URL evidence.
- Preserve QA build inputs: exact QA API origin, Auth URL
  `https://yqngxhryzklrhhryzzoi.supabase.co` and existing browser-public publishable key
  only. No server key in Angular. Production origin remains unknown/out of scope.

## Short deployment sequence — after separate approval only

1. **Approve** exact SHA/targets, maintenance, three migrations/new-table grants,
   necessary QA-only Auth settings and bounded fixture writes/one email. Resolve or
   acknowledge the frontend source gap. Freeze `git archive` of candidate into an
   empty private directory; record tree/archive checksum. Never upload dirty checkout.
   Use existing free local `pg_dump` before writes or obtain a current explicit
   data-risk waiver (the previous rollout's waiver does not carry forward). No new
   backup platform, paid resource, registry or full duplicate CI/restore campaign.
2. **Pause testers, stop/drain existing API**, confirm no serving writer; capture
   history/data-count/grant/cover prechecks. Downtime is acceptable; do not seed/reset QA.
3. **Migrate once** as separate owner, bounded lock/statement timeouts, one operator.
   From frozen source, restore pinned dotnet-ef **10.0.11**, generate/review only the
   range SQL, then use native EF update (not both execution routes):

   ```sh
   # One-shot owner process: privately supply ConnectionStrings__Default;
   # no Test/E2E/development fallback, runtime-role credential or --connection secret.
   dotnet tool restore
   dotnet ef migrations script 20261124041656_AddSteamSecureLinkTransactions \
     20261125190122_AddManualPickerExclusion --project src/backend/GameLibrary.Core \
     --startup-project src/backend/GameLibrary.Api --context GameLibraryDbContext \
     --output "$QA_PRIVATE_RECEIPTS/pending-ef.sql"
   dotnet ef database update 20261125190122_AddManualPickerExclusion \
     --project src/backend/GameLibrary.Core --startup-project src/backend/GameLibrary.Api \
     --context GameLibraryDbContext
   ```

   Verify history 15/schema, apply only reviewed new-table grants, verify ACLs/data.
   No startup/predeploy migration; operator owner credentials never go into Railway.
4. **Deploy backend first** from archive, existing Railway target, repository-root
   `deploy/qa/Dockerfile.application`; retain Noble/glibc linux/amd64, non-root,
   0.5 CPU/500,000,000 bytes, one replica, port 10000, runtime VerifyFull and flags.
   Record deployment/image/source identity. Gate frontend on health, actual authenticated
   DB/new-table reads, auth/test fences and disabled-Steam smoke; liveness alone is insufficient.
5. **Deploy frontend from same archive**, existing Vercel project: repository-root
   upload, project root `src/frontend`, Node 24, `npm ci`, `npm run build:qa`, output
   `dist/game-library/browser`. Check QA API/Auth origins/E2E off/no dev or server
   secrets in output; record source/tree/checksum and READY ID, then promote only QA
   alias. Preserve protection/SPA/privacy headers; resolve recovery privacy/allowlist
   before exposure. Update old PWA shells online and verify candidate assets; resume
   testers for checklist. Record IDs/schema/config revision and pass/fail/pending results.

Reuse existing resources/quotas, no upgrades or new paid services. Railway metadata
reports **Hobby**, not free hosting: normal existing usage may be billable. Stop if
execution requires a new chargeable resource; do not promise zero existing-provider cost.

**Repair forward:** keep API/QA maintenance on migration, auth/data or security failure;
leave alias unpromoted on backend failure. After disconnect/unknown COMMIT, reread
primary history/schema before retry (earlier migrations may have committed). Repair
only the exact migration/grant/config/build fault, resume from observed head; rerun
affected smoke, not full CI. Code changes require a new reviewed SHA/normal checks.
Frontend failure: keep working API/schema, correct config/rebuild; do not replay user
writes. No Down/reset/data deletion or legacy-capable/linking-enabled rollback.

## Focused acceptance — manual/operator, not performed here

CI above is automated evidence using isolated databases/provider fakes, **not hosted
QA acceptance**. Existing warnings: Picker SCSS 4.13/4.00 kB, Vite native-loader/
CommonJS and Vitest poolOptions; no budgets/assertions/dependencies changed.
Use two disposable confirmed accounts and a small marked fixture set; preserve the
owner's data/link. Never run CI reset endpoints against QA.

- [ ] **Data/auth:** existing library/platform/notes/ratings/covers/counts intact;
  real login/reload/logout; account B cannot access A; runtime new-table access works;
  anonymous API 401 and E2E helpers 404.
- [ ] **Slots/rounds:** select Owned VideoGame and BoardGame, reload Home; independent
  slots/same-type replacement, active exclusion, no automatic status/log. Draw/Another,
  filter edit, mode switch, leave/reload/sign-in recover each mode independently;
  preserve history/shown IDs on filter edits, active-only Start over keeps filters;
  retain distinct NO_CANDIDATES/ALL_ALREADY_SHOWN without silent reset/relaxation.
- [ ] **Exclusions/staleness:** manual exclude/re-include preserves visibility/history;
  Completed VideoGames excluded independently, BoardGames unaffected. Two tabs:
  exclude/complete/delete/make proposed fixture non-Owned before Select; server rejects,
  recovery clears unavailable proposal, historical cards cannot become a new selection.
- [ ] **Home logging:** correct game/date/optional positive duration, one save/refetch;
  Cancel/failure changes no slots/rounds. No Picker logging; Library logging and
  Play Log view/edit retained. **Manage search:** mixed case/substring/no results/Clear,
  CRUD after filtering, no cross-user results.
- [ ] **Passwords:** hidden by default on login/register/recovery; keyboard/touch
  Show/Hide never submits, weakens validation or logs/copies secrets.
- [ ] **One real recovery email**, after privacy/recipient/redirect approval: request
  for tester A on stable QA while normal tester B session exists; neutral confirmation;
  open latest email in **same browser/device/origin**, storage available. Hosted link
  reaches `/reset-password`, URL values scrub, valid PKCE updates once; form/recovery
  SDK state clear, Sign in confirmation, normal B session preserved. Explicitly logout
  B/login A with new password; used link/direct reset fails safely. Record outcomes
  only, no credentials/codes/tokens/URLs. Cleanup failure never repeats update; local
  cleanup does not prove remote revocation after uncertain logout or invalidate old JWTs.
- [ ] **Actually installed PWA:** install stable alias on real device; record OS/browser,
  standalone launch and candidate assets. Library→catalog/Manage-child Back, reload/
  missing-history parent fallback, mobile Play Log, desktop non-redundancy, usable
  focus/touch and browser/OS Back/Forward where supported; no external loop/callback
  replay. **Installed-PWA validation has NOT been performed; emulation is insufficient.**
- [ ] **Steam stays retired/disabled:** three legacy routes 410/`STEAM_LINKING_RETIRED`,
  no proof cookie/provider redirect; status linking unavailable; authenticated valid
  QA Origin/JSON POST `/steam/link/v2/requests` → 503 `LINK_UNAVAILABLE`, anonymous
  owner operation → 401, empty callback → fixed failure redirect. No activation,
  real Steam initiation/import/unlink or existing-link modification.

## Gates / review decision

**Blocks execution/promotion:** no execution authorization yet; unresolved/unaccepted
frontend provenance; missing exact-target migration-owner access, reviewed grants,
fresh prechecks or current backup/risk decision; incorrect origins/flags. Candidate
CI is green. Privacy/exact-redirect review blocks exposing/testing recovery.

**Blocks declaring operational:** unavailable QA testers/two-user and hosted data/
feature smoke; unverified email delivery/template/CAPTCHA/redirect/cleanup (GL-08);
missing installed-device evidence (GL-13). These can remain explicitly pending on
a safely deployed QA build only with owner acknowledgement, never be called passed.
Any data-isolation leak, credential exposure, schema corruption or linking activation
requires containment/repair, not deferred acceptance.

No action here is deployment approval. Report remains local/uncommitted; stop for review.

## Execution receipt — HELD, not deployed or operationally validated

### Stop decision and authority

The owner's follow-up explicitly required **both recovery-email requests and hosted
callbacks to remain inaccessible** until privacy is satisfied. Hiding the UI is
insufficient; without an existing verified control, hold before migrations/deployment.
No exception to the privacy gate was granted.

The frozen candidate has unconditional public `/forgot-password` and
`/reset-password` routes (`src/frontend/src/app/app.routes.ts:20–21`).
`ForgotPassword.onSubmit` calls the SDK's `resetPasswordForEmail` directly against
Supabase (`features/auth/forgot-password/forgot-password.ts:31`), not an API endpoint
that an existing backend switch could disable. The recovery client/environment has
no reviewed recovery-only feature switch. Existing SPA rewrites/headers and general
deployment protection do not establish the required isolation of both provider
email requests and callbacks. The missing redirect entry also is not a verified
recovery kill switch. No existing control satisfying the owner's condition was
verified; no new firewall rule, provider disablement, UI-only hiding or code change
was introduced to force completion.

**Result: hold before service pause, migrations, grants, deployment or configuration
changes.** This is a preflight hold, not a failed remote migration/deployment needing
rollback. No dependent deployment/smoke step was attempted after the hold.

### Rechecked facts / actual remote state

| Item | Result |
| --- | --- |
| Candidate | Exact commit/tree above verified locally; all five checks on run 45751444936 still SUCCESS, attempt 1; no CI rerun. |
| Backend | Existing `f7b02c2f-f4b4-4b57-aa81-1377c5f294e1` remains SUCCESS/RUNNING at source `1433cc5990b52839c28856061365b33b38d16419`, same image digest above. No pause/drain or new deployment. |
| Frontend | Existing QA alias remains on READY `dpl_HECWF8QDKKsTnY85rEs16ANfrvxB`; historical source SHA remains unknown from current provider evidence. No new deployment or promotion. |
| Resource identity | Railway project/service/environment and Vercel project/team/alias match the reviewed QA targets. Neon control plane reports `GameLibraryQa`, exact project/branch/direct read-write compute above; PostgreSQL 18.7/neondb, not in recovery. Supabase CLI confirms exact QA ref `yqngxhryzklrhhryzzoi` active/healthy, corroborated by the QA API's configured Auth metadata URL. No production target selected. |
| EF state | Fresh history still the exact expected 12 IDs through AddSteamSecureLinkTransactions. currently_playing/picker_rounds absent, exclusion column absent; zero cover rows/references. The three reviewed migrations remain **pending**, not applied. |
| Migration review | Generated SQL from frozen source contains exactly the reviewed three ordered IDs and additive operations. No unexpected migration, destructive data operation or broader grant was selected. |
| Runtime grants | Reviewed delta remains SELECT/INSERT/UPDATE on the two new tables only; neither grant was executed. Runtime privileges unchanged. |
| Steam | Live Production/QA settings preserve SecureLinkingEnabled=false, existing E2E flags false and absent/default-off SteamLinking test override; existing optional SteamIntegration=true unchanged. Candidate BuildReady=false and legacy constant-410 source unchanged. No Steam request/link/import/unlink or setting change performed. |

### QA configuration observations — no changes made

Read-only `supabase config pull --dry-run` targeted only the verified QA ref:
Site URL is `https://game-library-qa-web.vercel.app`; existing additional redirects
contain only `https://game-library-qa-web.vercel.app/`. The documented
`https://game-library-qa-web.vercel.app/reset-password` entry is **missing** and was
**not added** while the rollout is held. Email confirmation remains on and public
signup off. Full reset-template/SMTP/CAPTCHA/secure-password policy and provider-log
privacy are not certified by that partial configuration readback.

Vercel project settings identify the existing QA project, correct build/root/output
settings and no Git source connection. They do not prove edge/Auth callback-query
redaction or retention. Public provider documentation allows query-bearing request
metadata in logging; do not infer privacy from source URL scrubbing/no-referrer.
**Provider-log privacy, real email and hosted redirect remain pending.** No recovery
email, real link, recovery grant or normal-user session was requested/generated.
Only existence of old tester Keychain bindings was checked; passwords were not
read and no tester sign-in/fixture write was attempted. No recipient was selected.

### Local preparation and repairs (not remote execution)

- Frozen source is outside the repository in the private, FileVault-backed directory
  `~/Documents/GameLibrary-QA-Artifacts/qa-release-5e06c25-2026-11-26/`.
  Source archive SHA-256:
  `3f5b2b51ee6637a4b30bd3ca253ba0c440ea4ca7b5cdde921c68f1573385db03`.
  The working checkout/unrelated QA files were not used as deployment source.
- A read-only public-schema `pg_dump -Fc` succeeded using the existing operator
  binding, direct primary and **verify-full**, stored privately (0600/0700) on the
  FileVault volume. Size 47,617 bytes; SHA-256
  `66bca8ff7e4b3201d7b450bc65fe8acb1c9d08d715cedc6c6cd176cd40033282`.
  This is a local consistent dump, not a completed restore test or indefinite
  recovery guarantee. It preceded any service pause; require fresh prechecks/backup
  suitability review for a future execution window. No new cloud backup resource.
- Local PostgreSQL client initially lacked its configured CA file and did not
  connect. Mounting the existing trusted host CA bundle fixed that path; server
  certificate/hostname verification was never disabled or downgraded.
- The clean archive initially lacked restored assets/native tooling. Restored locked
  packages and pinned dotnet-ef 10.0.11, prepared the existing pinned host codec for
  migration-tool build only, then successfully generated `pending-ef.sql`. No native
  gate/CI rerun, application-code edit, migration apply or schema-tool bypass.
- Supabase dry-run initially required a local config file; a minimal private
  operator config outside the repository resolved that prerequisite. No config push.

### Smoke outcomes / resumption

| Check | Outcome |
| --- | --- |
| Automated candidate CI | Five existing checks PASS; observed only. |
| Target identity, direct owner read, schema/cover/config preflight | PASS for the specific read-only checks above; not authenticated application acceptance. |
| New schema/grants/runtime access | NOT RUN — migrations/grants held, new objects absent. |
| Candidate health/provenance/QA URL | NOT RUN — candidate not deployed; existing deployment identities recorded above. |
| Data/auth/isolation, slots/rounds/exclusions/staleness/logging/search/browser Back | NOT RUN — held before rollout and tester application writes; CI fakes do not substitute for hosted acceptance. |
| Real recovery email/hosted redirect/session cleanup | PENDING — privacy/isolation gate unsatisfied; zero emails/links generated. |
| Actually installed PWA | PENDING — no physical tester/device validation performed. |
| Hosted Steam retirement/disabled-v2 smoke for candidate | NOT RUN — candidate not deployed; source/live flags checked, existing controls preserved. |

Resume only after the operator satisfies the privacy gate, or a separately reviewed
and verified recovery-isolation control covers **both** requests and callbacks.
If isolation needs code, that is a new reviewed candidate/normal validation, not a
silent change to this pinned SHA. Reconfirm targets, current deployments, history,
backup suitability and explicit execution approval before remote writes.

**QA has not received this candidate. Operational validation is not complete.**
No database reset/data deletion, broader grant, paid resource, production/Steam
change, merge, push or report publication. This receipt remains local/uncommitted.

## Recovery privacy investigation — BLOCKED (2026-11-26 UTC)

**Decision: existing QA configuration does not establish prevention of sensitive
recovery-value retention. Gate unresolved, not PASS.** Provider documentation
explicitly supports query-bearing request records, but neither provider's inspected
configuration proves that recovery values are removed before logging. This is not
an assertion that an actual recovery secret was found in a log. No raw log rows
were retrieved, and absence of visible records is not being used as evidence.

### Hosted addresses and chain: verified targets versus unobserved behavior

The candidate's intended hosted callback is
`https://game-library-qa-web.vercel.app/reset-password`; its Auth service is
`https://yqngxhryzklrhhryzzoi.supabase.co`. These are the actual QA target origins,
not development or production. The current frontend remains the older deployment
recorded above, with unknown source SHA; it is **not** evidence that GL-08 is live.

The following is the source/documentation-derived GL-08 chain, **not an observed
email click or captured hosted redirect trace**. Bare endpoints and parameter names
are listed separately; no recovery link or credential value was generated:

| Step | Expected request / sensitive boundary | Evidence status |
| --- | --- | --- |
| Request email | Browser SDK POST to QA Supabase `/auth/v1/recover`; fixed `redirect_to` targets the callback above; body contains email and PKCE challenge/method. | Candidate `forgot-password.ts` and isolated PKCE client inspected. No request made. |
| Email handoff | Approved template uses `.ConfirmationURL`, pointing to QA Supabase `/auth/v1/verify`; query carries `token` verification material, `type` and `redirect_to`. SMTP, mailbox/security scanners or tracking redirects may see the whole link. | Standard template behavior documented [S1]; actual saved recovery template, SMTP/tracking settings and intermediaries not established by the partial CLI readback. |
| Provider redirect | Supabase redeems verification material, then redirects to the QA callback with PKCE `code`; failure may return error parameters. Redirect `Location` and any incoming `Referer` are additional possible logging fields. | Required GL-08 PKCE behavior, not a verified QA response/status/Location chain. Deployed Auth version and redirect response's referrer policy unverified. |
| Frontend arrival | HTTPS GET of `/reset-password` with code reaches Vercel before any application JavaScript. SPA rewrite serves the shell. | Candidate routing/config inspected; cannot prove sensitive request handling from a query-free root fetch. |
| Exchange/update | Early scrub hands code transiently to the isolated SDK; POST `/auth/v1/token` with `grant_type=pkce` sends code/verifier in body. Password update uses `/auth/v1/user`; local-scope sign-out uses `/auth/v1/logout`. Session response bodies and Authorization headers are sensitive too. | Candidate client/reset component inspected; no exchanges, updates or sign-outs attempted. |

Read-only QA `supabase config pull --dry-run` again returned `wrote:false`, Site URL
`https://game-library-qa-web.vercel.app`, additional redirects containing only that
origin plus `/`, signup off and email confirmations on. The explicit documented
`/reset-password` entry is still absent. **Do not infer root fallback or isolation
from that omission:** current upstream Auth `IsRedirectURLValid` accepts matching
Site URL scheme/host/port irrespective of path [S2]. Upstream master is not proof of
QA's deployed version; effective callback selection remains unobserved. Signup off,
rate limits, PKCE and short code lifetime are not logging non-retention controls.

### Read-only findings and logging-layer inventory

Vercel reads were scoped to project `prj_gBLe18G6bC37dxQWiJk4pjDrSrzK`, team
`team_06vOR8VzjmIVJfhtgodwg1wL`. Supabase CLI explicitly targeted
`yqngxhryzklrhhryzzoi`; the development-scoped Supabase MCP was not used as QA
evidence. No environment values were decrypted or credentials displayed.

| Layer | Verified observation / authoritative behavior | Privacy conclusion / missing evidence |
| --- | --- | --- |
| Vercel CDN, routing, rewrite and request logs | Angular/static project, SPA rewrite. Native Runtime Logs include static-cache requests and CDN/rewrite/redirect resources; request details include **Search Params** [V1]. Log-drain schema also defines query-inclusive `proxy.path` and `log/path` [V2]. | Static hosting is not log-free. No inspected project field establishes query omission or pre-ingestion recovery redaction in native, firewall/security or internal/support logs. |
| Vercel export/observability | Project-scoped drains returned `[]`; firewall read returned `configured:false` (default firewall still applies). Observability Plus read explicitly returned 404/not enabled. Project log/redaction/retention fields absent/null. | Establishes only those specific settings, not native non-retention or a verified isolation control. No new drain, firewall or monitoring resource was created. |
| Supabase edge/CDN, TLS terminators and API gateway | Documented `edge_logs` fields include `request.url`, `request.search`, `request.path` and `request.headers.referer` [S3]. Gateway capture's header allowlist excludes Authorization/apikey; response allowlist does not list Location. | Query/URL support is explicit. Whether recovery token/code values are redacted, including internal proxy/WAF/error/trace records or redirect Location, is unverified. The public header allowlist is not a guarantee for every service, body or internal log. |
| Supabase Auth service, audit and database diagnostics | Separate `auth_logs` contain path, referer, message and error/event metadata; `auth_audit_logs` exist [S3]. Password reset/request/update events are audited. Disabling optional `auth.audit_log_entries` writes does not disable external audit storage [S4]. Postgres statement/error logging can contain sensitive values [S5]. | Audit events themselves need not contain secrets, but this does not establish query/body/credential exclusion across service errors, tracing, Auth database diagnostics or exports. Actual QA audit-storage/SQL-logging/drain settings and internal retention were not established; no managed Auth schema was queried or changed. Protocol-required Auth state is distinct from log retention. |
| Email transport, tracking and security gateways | Supabase documents link rewriting by external tracking and link prefetch by mail security scanners; recommends tracking off [S1]. | Actual sender/provider, tracking, message/log retention and scanner chain unknown. Stored email content is necessarily a delivery boundary, not proof of a URL-log leak. Any link-click logs/telemetry require separate review. |
| Candidate Angular, SDK and browser telemetry | Source matches the pinned candidate for reviewed recovery/main/index/interceptor/config files. `captureRecoveryCode` strips query/fragment before bootstrap, debug is false, errors are generic and recovery exceptions are caught. No analytics/replay SDK or integration found in inspected source/package; bootstrap retains `console.error`. | Useful application protections, not server-log sanitization. Do not add raw error/URL/body reporting. Browser history, extensions, developer tooling/HARs and TLS-inspecting client proxies may see values before scrubbing; avoid recordings containing credentials. Fragments are not sent in HTTP requests, but scripts/replay could capture them. |
| Hosted HTML and optional Vercel telemetry | Query-free GET of QA `/` returned 200 at the same URL, `Server: Vercel`, `Referrer-Policy: no-referrer`, public/must-revalidate shell caching, one `main-RWO6TNQ2.js` script and no tested telemetry-script markers in that HTML. Project has Web Analytics/Speed Insights IDs; Speed Insights reports `hasData:false`. | No-referrer is verified only for that response, not the Auth redirect. HTML markers/IDs do not prove execution order, absence of dynamically loaded telemetry, callback behavior or payload redaction. The older deployed HTML did not contain the candidate's no-referrer meta marker; do not substitute source evidence for deployed provenance. No hosted JavaScript was executed or callback route probed. |
| Application API, Railway proxy/logs, application database | Recovery SDK talks directly to Supabase; the QA API `https://game-library-qa-api-qa.up.railway.app` is not the recovery request/verify/exchange endpoint. API interceptor applies tokens only to API-origin requests, not a callback URL forwarder. | No evidence the recovery query is forwarded to Railway/Neon by this flow. Their normal request logs are not the primary blocker, nor a place to fix Supabase/Vercel logs. No new API request/log export was performed for this investigation. |
| Service worker/cache and other observers | Candidate PWA config caches the static shell, with no Auth response/data-cache rule. No separately managed proxy or replay integration identified in inspected configuration. | Shell caching is not query-log suppression. Extra operator-managed collectors, team-wide integrations and internal provider copies remain subject to operator/provider confirmation, not assumed absent. |

Documented **customer-visible** retention is not zero: Vercel Hobby 1 hour, Pro
1 day, Enterprise 3 days, or 30 days with Observability Plus [V1]; Supabase Free
1 day, Pro 7, Team 28, Enterprise 90 [S6]. Actual QA plan/retention and internal
security/support/backup retention were not established by these readbacks. These
published windows do not certify deletion from every downstream/internal copy.
Shorter retention, dashboard filters and lack of exported drains cannot satisfy
the requirement to prevent sensitive values being retained in the first place.

### Smallest remediation and cost: supported limits, not an invented fix

**No complete supported existing-plan remediation was established.** The smallest
potential change that preserves approved GL-08 is provider-supported omission or
redaction **before retention**, covering both Vercel's incoming callback request
and Supabase's verification/redirect/Auth traffic, plus any actual mail/telemetry
collectors. Availability, exact settings, scope and price require written provider
confirmation; do not label this an available free toggle or promise it resolves the
gate. No paid upgrade has been shown to supply that guarantee, and none is approved.

Supported narrower measures are not complete remedies:

- Vercel Web Analytics and Speed Insights support `beforeSend` event rejection/URL
  modification [V3, V4]. If such telemetry is actually present, excluding recovery
  and other credential-bearing events before transmission is supported; do not add
  an SDK solely to solve this investigation. This needs review/testing if changed,
  not a paid native-log redaction feature. It cannot sanitize the initial CDN/Auth
  request and is not being prescribed as a fix for an unverified active collector.
- External mail tracking can be turned off per provider [S1]; current applicability
  and any provider charge are unknown. That does not remove native gateway logs or
  ordinary mailbox delivery storage.
- Vercel drains require Pro/Enterprise and cost **$0.50 per billed uncompressed GB**,
  plus applicable plan/destination charges [V5]. Filtering or sanitizing an export
  does not demonstrate sanitization of provider-native copies; adding a drain is
  unnecessary cost here. Observability upgrades are not a privacy remedy.
- Client scrubbing, no-referrer, rewrites, a fronting proxy, reduced sampling and
  hiding the UI cannot retroactively remove the URL seen at an upstream edge.
  A proxy would add a logging boundary, not prove existing provider non-retention.

Investigation incurred **no new resource/subscription purchase**. Complete
remediation cost remains **unknown / provider quote required**, not $0. If native
non-retention cannot be supported on the approved flow, return for a separately
approved specification/design decision. Do not silently switch to implicit tokens,
OTP/token-hash templates, self-hosting or a different callback architecture.

### Exact next operator action (no authorization to execute changes)

1. **Keep rollout held.** Using existing provider support channels, request written
   answers for the exact QA scopes above; do not attach real links, email bodies,
   keys, tokens, passwords, raw logs or credential-bearing screenshots:
   - **Vercel:** For this Angular/static project, does the incoming
     `/reset-password` request retain query values (including `code` and error
     parameters) or credential-bearing Referer in CDN/cache/rewrite/redirect,
     native runtime, firewall/security, traces, support or exported records?
     Identify default redaction, its timing, all retained fields/copies and
     retention. Is there a supported pre-retention exclusion/redaction control
     for all copies? Supply exact setting/API, current-plan eligibility, price and
     a noncredential verification procedure; distinguish native logs from drains.
   - **Supabase:** For QA `/auth/v1/verify`, `/recover`, `/token`, `/user` and
     `/logout`, confirm omission/redaction of verification query material, code,
     verifier, passwords, session bodies, Authorization, Referer and redirect
     Location across edge/CDN/gateway, Auth/error/audit, database diagnostics,
     traces, drains and internal copies. Supply exact supported controls,
     applicable Auth version, plan/price and retention, not just UI filters or
     the optional database-audit toggle. Ask whether same-Site-URL paths are
     accepted without an explicit additional entry on this deployed version.
2. In QA Auth dashboard, **read only** the saved Reset Password template, URL
   Configuration, SMTP provider/tracking, Auth audit settings and configured drains;
   inventory any external collectors/scanners with the owner. Record only a
   secret-free settings summary and actual plan/retention. Do not press Send/Test,
   preview/generate a live link, edit a template or copy SMTP credentials. The CLI
   dry-run inspected here exposes only a subset, not proof of these settings.
3. Bring those answers and any quoted cost back for review. If both providers
   confirm a supported complete control, propose only the minimal named settings
   and verification under **separate approval**; none were changed in this task.
   If either cannot establish the behavior, retain BLOCKED. Do not waive the gate.

**Safe verification proposal, not executed:** first obtain provider evidence of
the effective pre-retention policy and all copies. Under separate authorization,
use unmistakably noncredential canaries in a provider-approved diagnostic/test
fixture, never a generated recovery link or real recovery POST. For a callback
check, an HTTP-only client must not execute SDK code or follow into Auth; do not
substitute a mock/code canary's rejected response for proof about successful
redirects. Require provider-backed coverage of success, redirect, cached/rewrite
and error paths, including sensitive bodies/headers. Inspect identified records
containing only sanitized fields, or explicit policy/drop counters, with a harmless
positive control proving logging was active. Missing records alone cannot pass;
customer-visible checks cannot prove internal non-retention without provider
attestation. Test application scrubbing/telemetry locally with mocked Auth, without
shipping traces/HARs containing secrets. Real delivery and hosted redirect validation
remain pending until privacy passes and a separately authorized operator test exists.

### Evidence references and task boundary

Authoritative pages inspected (and the upstream-source limitation noted above):

- [S1 — Supabase email templates, ConfirmationURL, tracking and prefetch](https://supabase.com/docs/guides/auth/auth-email-templates).
- [S2 — Supabase Redirect URLs](https://supabase.com/docs/guides/auth/redirect-urls) and [current upstream redirect validation, not a QA version attestation](https://github.com/supabase/auth/blob/master/internal/utilities/request.go).
- [S3 — Supabase log sources, fields and captured-header allowlists](https://supabase.com/docs/guides/observability/log-field-reference).
- [S4 — Auth audit logs / optional database writes](https://supabase.com/docs/guides/auth/audit-logs).
- [S5 — Logging configuration and sensitive statement/message warning](https://supabase.com/docs/guides/observability/configure-logging).
- [S6 — Supabase logs and retention](https://supabase.com/docs/guides/observability/logs); [current changelog](https://supabase.com/changelog.md) reviewed for CLI/logging changes, not a recovery-redaction guarantee.
- [V1 — Vercel native runtime/request logs, Search Params and retention](https://vercel.com/docs/logs/runtime).
- [V2 — Vercel log drain fields and query-inclusive path filters](https://vercel.com/docs/drains/reference/logs).
- [V3 — Web Analytics event redaction](https://vercel.com/docs/analytics/redacting-sensitive-data).
- [V4 — Speed Insights beforeSend](https://vercel.com/docs/speed-insights/package).
- [V5 — Vercel drains availability and usage cost](https://vercel.com/docs/drains).

Only this existing local report was edited. No recovery/verification endpoint was
invoked, no synthetic callback probe or real link/email generated, no raw sensitive
logs fetched, no isolation control implemented. No migrations, grants, deployments,
remote settings, production/Steam changes, CI reruns, commits or pushes. Documentation
scope/whitespace checked; application tests/build were not rerun for this report-only
task. **Stopped for review; candidate remains undeployed and recovery not certified.**

## QA candidate without GL-08 — STOPPED for security review (2026-11-26 UTC)

**No replacement candidate prepared.** The GL-08 commit is textually revertible,
but a revert alone cannot satisfy the requested absence of application recovery
callback processing. Removing the recovery routes would not disable the normal
Supabase client's pre-router URL-session detection. Fixing that requires a reviewed
change to the normal authentication boundary, not merely removing GL-08 screens.
Following the owner's instruction to stop for security-sensitive dependencies,
no application change/revert was applied and no release branch was created.
QA, `dev`, the current feature branch and all other reviewed feature code remain
unchanged. This section is an assessment/proposed diff, not deployment approval.

### History and separation assessment

Local history was inspected without fetching, changing branches or rewriting refs:

| Scope | Exact commit / dependency |
| --- | --- |
| Requested release base | `5e06c2529794186b8d7935ce0606f847d906961a`, tree `ba7b81cf451ee4f3df5af8802be063f5f961da49`. Current HEAD `641df0a0053ad84924488cfab762893aa80c36ec` has that **identical tracked tree**; local baseline tests below therefore exercise the candidate's source, not a newer dev HEAD. |
| GL-07 | `e0f26c6f7e8c6910763dbfec82e2c492c72eb63c`, merged as PR #21 / `d7554317ffb7b5cce6e06fd622a5996e69d3ee10`, precedes GL-08. Login/register password visibility is independently retained; GL-08 only adds recovery links/confirmation presentation to Login, not the existing Show/Hide implementation. |
| GL-08 | Single feature commit `4ebb3b9dbb5f5a71be2c76d7c12620dc6e810cff`, merged as PR #22 / `85af24579317d638b78369654ca3d12258a0ad39`. Changes 22 files: 19 frontend files and three feature documents. No backend, EF, migration, package or lockfile change. |
| GL-13 | `641df0a0053ad84924488cfab762893aa80c36ec`, merged as PR #23 / requested base. No direct code import of the recovery client. Its approved spec nevertheless explicitly retains callback scrubbing and the single stable router outlet (`specs/022-pwa-back-navigation/spec.md:33–39,55–57`). Reverting the GL-08 outlet correction indiscriminately would discard that retained navigation assumption. |

`git show --format= --binary 4ebb3b9…` was passed to
`git apply --check --reverse -`: **exit 0, check only, no patch applied**. This
establishes textual applicability, not semantic safety. Choosing pre-GL-08
`d755431` instead would also omit GL-13, so it does not meet the retention request.

### Exact security dependency: ordinary Auth consumes URL sessions before routing

1. `src/frontend/src/app/core/auth/supabase-client.ts:6–10` calls `createClient`
   with no Auth overrides. This factory and `auth.service.ts` are unchanged from
   pre-GL-08 `d755431` through the requested base. The installed, locked
   `@supabase/auth-js` is **2.112.3**; Supabase JS defaults are
   `detectSessionInUrl:true`, `flowType:'implicit'` (installed
   `@supabase/supabase-js/src/lib/constants.ts:40–45`).
2. Installed `GoTrueClient.ts:650–710,3825–3975` reads query/fragment parameters on
   initialization, validates an implicit session through the provider's user
   endpoint, saves it and emits `PASSWORD_RECOVERY` for `type=recovery`, without
   requiring any particular Angular route. Real tokens still require provider
   validation; this is **not** evidence that fabricated tokens authenticate remotely.
3. `AuthService` starts initialization in its constructor and adopts sessions from
   both `getSession()` and its event callback without excluding recovery events
   (`auth.service.ts:34–46,102–118`). `App` injects it, and GL-13's environment
   initializer also injects it through BackNavigation. This happens before a missing
   recovery route/guard could provide isolation.
4. GL-08's `main.ts` calls `captureRecoveryCode` **before bootstrap**. Its helper
   scrubs canonical/encoded/trailing/matrix `/reset-password` paths before the
   normal SDK sees them. A literal GL-08 revert removes that defense as well as
   the isolated client and form. Retaining the unchanged scrubber would protect
   those paths, but it deliberately leaves non-reset auth URLs unchanged; root and
   `/login` implicit recovery callbacks remain processable by the ordinary client.
5. Globally disabling URL detection, filtering Auth events after SDK initialization,
   or inventing a new callback classifier is not a safe unreviewed substitute.
   Normal signup/email confirmation and persisted-session restoration must keep
   working, and an event-only filter is too late to prevent SDK storage/adoption.
   The GL-08 specification explicitly preserves the normal implicit client, while
   GL-13 preserves its existing callback/privacy protections. A new rejection-only
   pre-bootstrap/normal-client policy needs explicit security acceptance criteria.

**Conclusion:** application-initiated email calls and the GL-08 password-update
screen are separable, but absence of recovery callback consumption on application
routes is **not established by that removal**. No candidate is being represented as
unable to send recovery requests or process callbacks while the original source is
unchanged. A router 404, guard redirect or hidden link is insufficient proof.

### Proposed minimal diff — not applied; approval dependency first

If the normal-client callback boundary is separately reviewed and approved, prefer
a local dedicated branch such as `release/qa-5e06c25-without-gl08`, explicitly based
on `5e06c2529794186b8d7935ce0606f847d906961a`, not moving dev:

- Scoped inverse of GL-08's application functionality: remove ForgotPassword and
  ResetPassword components/templates, public route entries/imports, isolated
  recovery-client/grant wiring, Login's recovery link/completion notice and the
  guest-guard completion exception. Remove obsolete feature-only mocks/positive
  recovery tests, replacing them with **negative** request/callback tests, not just
  a smaller green test count. Retain feature documentation as historical evidence.
- Preserve **GL-07** login/register controls, payloads and validation. Preserve
  **GL-13** BackNavigation, stable outlet/layout, guard/history/account regressions
  and no-referrer metadata/headers; do not blindly reverse those shared protections.
- Resolve the normal implicit client's rejection boundary **before** deleting its
  current startup scrubber. Review canonical/encoded/matrix callback paths, root
  fallback, login/other route entry, implicit fragments, PKCE/error parameters and
  existing normal sessions. Require no recovery exchange, user lookup, session
  adoption/storage or password update from rejected callbacks, alongside normal
  signup confirmation/sign-in/restoration controls. No implementation choice is
  approved or silently made by this proposed diff.
- Other reviewed features stay based on the original tree: Currently Playing,
  per-mode Picker recovery, Home logging, manual/Completed exclusions, Manage
  search and GL-13. No backend, Steam, dependency or infrastructure edits needed
  merely to remove the GL-08 application surface.

**Migration impact: none from GL-08 exclusion.** The three previously reviewed
pending migrations remain exactly AddCurrentlyPlayingSlots, AddPickerRounds and
AddManualPickerExclusion (full IDs above); the same two-table runtime grant delta
remains necessary for those retained features. No new migration, Down, data reset
or grant broadening is proposed. This is local source-history analysis, **not** a
fresh remote database check; nothing was applied.

### Local validation actually executed

All tests use existing local dependencies, with Angular CLI analytics disabled.
These are **unchanged-source baseline results**, not proof of a reverted release:

| Check | Result / scope |
| --- | --- |
| Focused authentication/routing/affected screens | `NG_CLI_ANALYTICS=false npm test -- --watch=false` with includes for `src/app/core/auth/**/*.spec.ts`, `src/app/features/auth/**/*.spec.ts`, `src/app/core/navigation/**/*.spec.ts`, `src/app/app.spec.ts`, `src/app/core/health/**/*.spec.ts`, `src/app/features/play-log/play-log-page/play-log-page.spec.ts`: **153 PASS / 13 files**. Covers GL-07, guards, ordinary authentication, recovery boundary, GL-13/router and affected shell/screens. |
| Frontend regression suite | `NG_CLI_ANALYTICS=false npm test -- --watch=false`: **647 PASS / 44 files** on the candidate-equivalent tree, including the other retained frontend feature regressions. Test application bundling succeeds. |
| Real SDK dependency probe | Inline Node + installed jsdom + actual Supabase client 2.112.3, synthetic implicit recovery URL parameters only, all provider requests fulfilled in memory and global real fetch replaced with a throwing stub. For each of `/reset-password`, `/` and `/login`, ordinary client initialization emitted PASSWORD_RECOVERY and returned a session after one mocked GET `/auth/v1/user`; **3/3 scenarios confirmed the dependency, zero network/recover requests**. Persistence/auto-refresh were disabled only in this diagnostic to avoid storage/timer side effects; default implicit flow/URL detection were retained. No token, link or real account generated at a provider. |
| Probe interpretation | `/reset-password` scenario models the SDK input **after a plain revert removes the scrubber**, not the current candidate's scrubbed startup. Root/login scenarios model the unmodified normal-client boundary, which the existing reset-path scrubber does not cover. Mock success models a valid provider-confirmed session; no claim of hosted exploit, real recovery success or forged-token acceptance. |
| Revert applicability | Reverse patch `--check` PASS, not applied. Working tracked tree still identical to the pinned candidate. |
| Deferred | No replacement candidate build/lint/type/desktop-mobile E2E or negative callback acceptance claim: source preparation stopped before edits. No hosted, installed-PWA, provider or backend/database test was attempted. Existing exact-SHA CI is historical and cannot certify a future changed candidate. |

Local test runner reports existing Vite native-config/CommonJS and Vitest removed
`poolOptions` deprecation warnings. They did not fail either suite; configuration
was not changed or warnings suppressed. No CI was triggered or rerun.

### Residual provider behavior and exact next review action

Even a correctly reviewed future code-only exclusion cannot disable Supabase's
public recovery service. Other clients using public configuration, admin tooling
or already-issued links can still contact `/auth/v1/recover` or `/auth/v1/verify`.
It cannot revoke existing links/sessions, invalidate running old tabs/PWA bundles,
control the saved email template/redirect rules or prevent Vercel/Supabase/mail
infrastructure from receiving/logging a URL before application rejection. There is
no promise of provider-wide inaccessibility, zero retained queries or closure of
the privacy gate documented above. No provider behavior/configuration was freshly
queried in this assessment; earlier evidence and uncertainties remain historical.

**Next owner action:** review the normal implicit-client dependency and explicitly
authorize a narrowly specified **rejection-only authentication startup boundary**,
with preservation tests for normal signup/email confirmation, sign-in and existing
sessions, before preparing the branch/scoped revert. If that scope is not approved,
retain the hold; do not accept UI removal as isolation or reinterpret the earlier
requirement covering provider requests/callbacks. Any future rollout needs separate
candidate/CI and execution approval and an explicit decision on residual provider
behavior; this task does not waive that condition or reopen remote execution.

Only this local release report changed. No branch/ref/source/index modification,
commit, push, provider contact, email, remote request/configuration, deployment,
migration/grant, Steam or production operation. **Stopped for review: no safe
GL-08-free candidate certified.**

## Local release branch / rejection boundary — prepared; QA BLOCKED (2026-11-26 UTC)

The owner explicitly authorized the narrow startup boundary after the dependency
assessment. Created **local** branch `release/qa-5e06c25-without-gl08` directly from
`5e06c2529794186b8d7935ce0606f847d906961a`. HEAD remains that exact SHA; all changes
are unstaged/uncommitted. There is **no new release commit or exact-SHA CI receipt**.
`dev`, its remote ref and the previous feature branch were not rewritten. QA was
not contacted or changed; all provider-state observations above remain historical.

**Recommendation: GO for local diff/security review only; BLOCKED for QA rollout.**
Application recovery initiation and recognized callback processing are excluded by
the prepared source and local tests. Provider-wide recovery inaccessibility and
native-log non-retention are not established. The existing privacy gate is not
satisfied or waived, and the prior deployment/migration instructions are not an
authorization to deploy this uncommitted variant.

### Exact source scope / retained dependencies

This is a **scoped inverse of GL-08 functionality**, not a blanket Git revert of
`4ebb3b9`: retain shared security/layout fixes and historical specifications.
There are **24 changed frontend paths: 10 modified, 8 deleted, 6 added**, plus this
existing local release report. No dependency, package/lockfile, backend, EF, Steam,
provider configuration or CI-workflow change.

| Files | Prepared change |
| --- | --- |
| `src/frontend/src/app/core/auth/auth-startup.ts` (new) | One synchronous rejection/scrubbing function, with **no Angular/SDK imports**, no storage access, retained credentials, handoff, token manager or redirect destination input. |
| `src/frontend/src/main.ts` | Invoke rejection before `bootstrapApplication` and its environment initializers. Remove isolated recovery-code provider. Bootstrap failure logs a constant message, not a raw exception/URL. |
| `src/frontend/src/app/core/auth/supabase-client.ts` | Recheck at the **sole remaining application SDK factory**, before `createClient` starts initialization; disable automatic URL detection for a rejected factory input. Otherwise preserve existing implicit/detection/storage/refresh defaults; debug explicitly false. |
| `src/frontend/src/app/app.routes.ts`, `app.ts` | Remove recovery route imports/entries and obsolete public-layout names; retain normal guarded routes. |
| `src/frontend/src/app/features/auth/login/login.ts`, `login.html` | Remove recovery link/completion state/notice only. Login files otherwise return to GL-07's implementation. Password visibility, validation, input identity and explicit sign-in remain. |
| `src/frontend/src/app/core/auth/auth.guard.ts`, `auth.guard.spec.ts` | Remove recovery-completion guest-guard exception; test that obsolete navigation state cannot bypass the ordinary guard or clear a session. |
| `src/frontend/src/app/app.spec.ts`, `core/auth/testing/supabase-client.mock.ts` | Stable-outlet regression now covers Login/Register; remove recovery-only mock methods, retain correct shared unsubscribe behavior. |
| Deleted production paths | `core/auth/password-recovery-client.ts`; `features/auth/forgot-password/forgot-password.ts` and `.html`; `features/auth/reset-password/reset-password.ts` and `.html` (all under `src/frontend/src/app/`). No recovery request, code exchange or password-update application call remains. |
| Replaced positive recovery tests | Delete `src/frontend/src/app/core/auth/password-recovery-client.spec.ts`, `src/frontend/src/app/features/auth/password-reset.spec.ts`, `src/frontend/e2e/password-reset.spec.ts`; replace with the negative/normal-control tests below, not a test-count reduction as proof. |
| New tests/config | `src/frontend/src/app/core/auth/auth-startup.spec.ts`, `supabase-client.spec.ts`; `src/frontend/src/main.spec.ts`; `src/frontend/e2e/recovery-rejection.spec.ts`; `src/frontend/playwright.recovery-release.config.ts`. The latter starts only Angular, never the backend/Postgres/Steam test setup. |

Preserved unchanged: GL-07 Register/template/styles and visibility regressions;
GL-13 BackNavigation and single stable `app.html` outlet; `index.html` no-referrer
metadata, Vercel headers, PWA caching, AuthService, backend and all other release
feature implementations. A scoped `git diff --exit-code` confirmed no differences
in those protected files/directories, package/lockfile, tools, specifications or CI.
The existing Currently Playing/Picker/Home logging/exclusions/Manage search remain
in the original candidate tree. No new broad authentication architecture was needed
for the recognized-envelope rejection described here.

Reproducible local change-set fingerprint (not a commit/tree/artifact provenance
claim): **`c3fae19b59848614a1cfb1dec25440640ead8391613cd01e36f3306c003cd1c1`**.
Computed from the sorted 24 frontend paths changed against the pinned SHA, including
new untracked frontend files, as JSON rows `{path,status,sha256}` (null for deletes),
`json.dumps(rows,sort_keys=True,separators=(',',':')) + '\n'`, then SHA-256.
The report itself and generated/ignored test/build output are excluded.

### Rejection policy and initialization order

Re-inspected the **installed, locked auth-js 2.112.3** initialization path before
editing: `_initialize` reads query/fragment before Angular guards; it detects an
implicit grant or a code plus stored verifier, can call `/user`/exchange, save a
session and emit PASSWORD_RECOVERY. SDK parsing overwrites fragment values with
query values and collapses duplicates; the rejection function instead inspects
**all** type values in **both** sources before that loss of information.

- Reject `/reset-password` and `/forgot-password`, including decoded first-segment,
  matrix, trailing-slash and child variants. Malformed path decoding fails closed.
- On **any** path, reject a recovery type marker, including duplicate/mixed
  query/fragment values and case/space variants. Also reject `code`, `token`,
  `token_hash` and provider error envelopes (`error`, `error_code`,
  `error_description`) in either source. Opaque PKCE/verification links cannot
  reliably identify purpose and are **not a supported successful callback of this
  normal implicit client**; they are not exchanged. Provider failures now return
  to Sign in without retaining/displaying their raw error text.
- Replace the whole rejected URL/history state with fixed same-origin `/login`,
  dropping all query/fragment values, never preserving arbitrary destinations.
  Do not log callback contents, create an isolated client, read/delete verifiers,
  sign out, clear storage or mutate an unrelated normal session. The ordinary
  guest guard may subsequently send an already-authenticated user to Home.
- If URL cleanup throws, fail before bootstrap/client construction with a constant
  error and no original exception/cause. The factory repeats the check even if
  invoked independently; normal startup already cleaned by main is idempotent.
- Preserve explicit password sign-in, existing SDK session restoration/refresh and
  supported ordinary implicit callbacks. Actual-SDK tests exercise signup,
  magiclink, invite, email_change and untyped implicit success as positive controls.
  Normal SDK refresh/expiry behavior remains authoritative for an already-expired
  session; rejection itself performs no logout or session mutation.

This is a **startup/factory envelope boundary**, not a cryptographic assertion of
bearer-token provenance or a new authentication protocol. A bearer session manually
repackaged to remove/change recovery markers is indistinguishable here from an
ordinary valid implicit callback. Preventing all such credential reuse, or revoking
previously stored sessions/other running clients, would require a separately reviewed
broader identity/session policy; that guarantee is **not claimed** by this candidate.
In-document fragment changes after boot do not rerun startup or cause this SDK to
reinitialize; this is not a general browser-history/URL-lifecycle scrubber. Browser
E2E direct-entry cases explicitly start a fresh document rather than confusing a
same-document hash navigation with a new startup.

### Final local validation and limitations

Commands from `src/frontend`, with `NG_CLI_ANALYTICS=false` for Angular commands:

| Verification | Final result |
| --- | --- |
| Focused main/Auth/visibility/guards/navigation/shell suite | **149 PASS / 12 files**. `npm test -- --watch=false --include='src/main.spec.ts' --include='src/app/core/auth/**/*.spec.ts' --include='src/app/features/auth/**/*.spec.ts' --include='src/app/core/navigation/**/*.spec.ts' --include='src/app/app.spec.ts'`. |
| Full affected frontend regression suite | `npm test -- --watch=false`: **654 PASS / 45 files**. No backend suite run. |
| Focused browser run | `npm run e2e -- --config playwright.recovery-release.config.ts --retries=0`: **18/18 PASS**, **9 desktop +9 Pixel 7-emulated mobile**, one worker, no retries in the final run. Includes all five existing GL-13 browser scenarios and four new Auth/GL-07 scenarios per device. |
| Angular production build | `npm run build`: **PASS**, initial **682.23 kB**, estimated transfer **164.51 kB**; local artifacts only, no deployment. |
| Lint | `npm run lint`: **PASS**. |
| Configured TypeScript checks | `tsc --noEmit -p tsconfig.app.json` and `tsc --noEmit -p tsconfig.spec.json`: **PASS**. |
| Supplementary standalone E2E type check | Not established: command-line tsc first required `--ignoreConfig`, then found no installed `@types/node`. There is no configured separate E2E tsc target; Playwright successfully transpiled/executed the files. No dependency added just to claim this optional check. |
| Scope/whitespace | `git diff --check`: PASS; protected-source diff empty; application source search has one remaining `createClient` call at the guarded factory and no recovery-email/exchange/password-update call. |

Negative tests observe **positive SDK initialization evidence** (ordinary storage
read), no Auth network call, no callback session adoption, no ordinary-session
write/removal, no PASSWORD_RECOVERY/SIGNED_OUT event and unchanged stale isolated
state/verifiers. Main tests assert scrubbing before bootstrap and no bootstrap on
cleanup failure. Factory tests run the actual SDK and normal AuthService with only
HTTP responses faked; valid-session preservation is byte-for-byte. Browser tests
run actual main/factory/SDK storage with network interception; supported signup is
a positive control that performs its expected mocked `/user` call and persists/
restores a normal session. Browser explicit sign-in uses the existing E2E fake
application Auth boundary, while real normal-client sign-in is covered by the
actual-SDK unit test. None is hosted/provider privacy evidence.

Initial local runs found test-harness defects: Angular does not support relative
`vi.mock` and did not observe a package spy through its bundling; removed those
mocks in favor of real SDK/state/network assertions. Browser direct-entry loops
initially made same-document hash navigations, and the form-transition fixture
could target a departing form. Fresh documents and explicit Login/input/payload
readiness assertions corrected the tests without changing production behavior or
weakening no-request/session-preservation assertions. An isolated desktop GL-07
diagnostic passed; the subsequent complete 18-test run passed. Initial failures are
not described as zero-flake first-attempt success. Diagnostic trace contains only
synthetic local data, is ignored by Git and was not published.

Warnings remain: pre-existing Picker SCSS budget warning (4.13 kB vs 4.00 kB,
130 bytes over), Vite native-config/CommonJS warning and Vitest `poolOptions`
deprecation. No budget/configuration/assertion was loosened. Mobile is Chromium
emulation, not physical-device, installed-PWA, Safari or manual accessibility proof.

### Database impact, external residuals and next operator action

**No schema/migration/grant change.** The retained feature migrations remain:
`20261125053304_AddCurrentlyPlayingSlots`, `20261125151437_AddPickerRounds`,
`20261125190122_AddManualPickerExclusion`, with the previously reviewed
SELECT/INSERT/UPDATE delta only on currently_playing and picker_rounds. None was
applied; the frontend-only E2E run started no database or migration machinery.
Backend bytes are unchanged from the pinned candidate. Future commit/CI/deployment
provenance must bind this changed frontend and unchanged backend to a newly reviewed
release SHA; the old five green checks do not certify this working-tree variant.

Residuals remain **BLOCKING under the previous no-waiver condition**:

1. Application code cannot make direct Supabase `/recover` or `/verify` inaccessible
   to other clients/public configuration, admin tooling, previously sent links or
   running old tabs/PWA bundles. No provider endpoints, old credentials or sessions
   were disabled/revoked by this local change.
2. A real callback request, even one rejected before app bootstrap, reaches Vercel
   before JavaScript runs. The boundary cannot redact provider-native CDN/proxy/
   firewall/Auth/audit/error/trace logs, redirect records, mail tracking or internal
   copies. Earlier Vercel Search Params / Supabase URL-search evidence and missing
   non-retention attestation are unchanged. No invisible-log inference is made.
3. Browser/extension/proxy observations, after-startup URL manipulation and manually
   repackaged bearer credentials are outside this narrow startup guarantee. This
   does not turn source exclusion into provider-wide isolation or privacy PASS.

**Next operator action:** review the uncommitted branch, rejection policy and tests,
including the explicit implicit-callback/provenance limitation. Keep QA held. To
resume, the owner must first resolve the existing provider privacy/inaccessibility
criteria or explicitly review a different release condition for the residual
provider behavior; no waiver is inferred here. Publication, final exact-SHA CI and
QA execution each require separate authorization. Do not deploy the old pinned SHA
expecting it to contain this uncommitted boundary. Provider questions above remain
pending; none were submitted in this task.

All changes remain local/uncommitted. No push, remote CI, deployment, migration,
grant, provider settings/email/link generation, provider contact, production or
Steam operation. Unrelated pre-existing QA files were not edited. **Stopped for
review: local preparation complete, privacy gate unresolved, rollout BLOCKED.**

## Original candidate QA execution — deployed under explicit exception (2026-11-26 UTC)

### Latest operator authority and preservation

The operator explicitly authorizes **original**
`5e06c2529794186b8d7935ce0606f847d906961a`, including GL-08, on the existing QA
resources only. The operator accepts temporary public reachability, possible
recovery initiation and possible provider-native sensitive callback-query retention.
**Pre-exposure recovery privacy verification is waived for this QA deployment
only.** This is risk acceptance, not logging-safety evidence, production approval,
permission to weaken authentication, enable Steam, send recovery email or generate
real recovery links. GL-08, if deployed, must remain **not operationally validated**.
Other security/data/migration/identity gates and the repair-forward procedure remain.

The uncommitted experimental branch and all its 24 changed frontend paths were
preserved. Created a separate clean detached worktree at the exact original SHA,
then an isolated deployment archive under
`~/Documents/GameLibrary-QA-Artifacts/qa-execute-original-5e06c25-2026-11-26/`.
Experimental patch/new-file backup and the pre-execution report copy are private
there. No reset, clean, discard, merge, experimental commit or push.

- Verified original commit/tree `5e06c2529794186b8d7935ce0606f847d906961a` /
  `ba7b81cf451ee4f3df5af8802be063f5f961da49`; clean detached checkout.
- Fresh archive SHA-256
  `3f5b2b51ee6637a4b30bd3ca253ba0c440ea4ca7b5cdde921c68f1573385db03`.
  Original recovery client/routes present; experimental auth-startup module absent.
- Re-read existing exact-SHA CI run **45751444936**, attempt **1**, all five required
  jobs SUCCESS; no rerun. Never substitute moving dev.
- Fresh Railway QA project/environment/service and unchanged baseline deployment
  `f7b02c2f-f4b4-4b57-aa81-1377c5f294e1` verified, source `1433cc5…`, same image digest.
  Existing Vercel QA alias still `dpl_HECWF8QDKKsTnY85rEs16ANfrvxB`; historical
  frontend source SHA remains unknown, not inferred from HTTP success.
- Fresh database history remains the expected 12 entries through
  `20261124041656_AddSteamSecureLinkTransactions`, with no new tables; zero managed
  covers/references. Exact QA targets remain the IDs/URLs in the reviewed plan.
- Live QA service still one replica, 0.5 CPU/500,000,000 bytes, existing Dockerfile,
  port 10000, 60-second drain, no predeploy migration or staged change. Secure linking
  false; legacy hard retirement/source BuildReady=false preserved. No Steam setting
  modification is authorized or performed.

The following is the exact SQL form of the already reviewed grant delta, **only
after those two tables exist**, to be verified after execution:

```sql
GRANT SELECT, INSERT, UPDATE ON TABLE public.currently_playing TO game_library_qa_runtime;
GRANT SELECT, INSERT, UPDATE ON TABLE public.picker_rounds TO game_library_qa_runtime;
```

No DELETE/ALL/default-privilege/schema/role/Auth/Storage grant is authorized.
Only the three previously reviewed EF migrations, in their recorded order, may be
applied. Native EF update remains the selected execution path; generated SQL is
review evidence, not a second apply route. Actual backup, pause, migration/grant,
backend/frontend and smoke results will be recorded below; this authority receipt
does not claim any of those have succeeded.

### Migration/grant receipt — completed before backend deployment

- Fresh private FileVault-backed public-schema custom dump, verify-full direct QA
  owner connection: **47,617 bytes**, SHA-256
  `614d80bc6bea41fa6ebe0575e3a1c35b783a41002cf90ecf213c59a7981b5ada`.
  Private 0600/0700 artifacts; not a restore-test claim.
- Stopped the existing QA API using the targeted Railway maintenance operation.
  Readback showed **no active deployments**, QA health 404 and **zero runtime-role
  PostgreSQL connections/active statements** before DDL. No serving old writer.
- Generated range SQL from the new frozen original source, byte-identical to the
  earlier reviewed 54-line SQL, SHA-256
  `c05ab67824f190b801485a8800a9516466db8079dd8473caf34f5fb1f446fcd5`.
  Exactly the three additive migration IDs; no unexpected/destructive operation.
- Applied once using **native EF 10.0.11**, owner credential supplied privately in
  subprocess environment, Production/no Test/E2E fallback, verify-full, bounded
  5-second lock/60-second statement budgets. Exit **0**, no retry or second SQL apply.
  Fresh primary history confirms **15 exact known IDs**, in order through
  `20261125190122_AddManualPickerExclusion`.
- Both new tables were owner-only before grants and have validated constraints.
  Executed only the two GRANT statements above in one transaction. Effective
  runtime SELECT/INSERT/UPDATE are true; DELETE/TRUNCATE/REFERENCES/TRIGGER false
  on both. Direct runtime-role authenticated reads succeed; both tables empty.
- Aggregate fingerprints of all **11 pre-existing application tables** match
  before backup, after pause and after migration (excluding only the newly added
  exclusion column from the LibraryEntry digest). Preserved **131 games/entries**,
  131 platform associations, two Libraries, one Platform, one Play Log and the
  existing Steam account/two legacy link rows; zero covers/references. No deletion,
  reset, backfill or mutation of existing private fields/link data.
- Both designated QA testers successfully signed in against QA Auth and accessed
  their existing Libraries before maintenance (131 and 0 games respectively).
  Secrets stayed in Keychain/process memory. Only local-scope logout of those new
  ordinary sessions; no recovery request, email, link or password change.
- Backend deployment was then submitted from the verified archive only; frontend
  remains gated on its provenance/health/authenticated new-table/Steam checks.

### Backend/frontend deployment receipt — completed

| Resource | Verified result |
| --- | --- |
| Original source | Both deployments came from isolated extractions of the same original archive/commit/tree above. Every tracked file compared with the clean detached original checkout before submission. GL-08 present; experimental rejection module absent. The dirty experimental checkout was never uploaded. |
| Railway backend | **`60fb3ebf-e089-4a35-b22e-dd138babbd5d`**, SUCCESS/running, created `2026-11-26T15:41:15.145Z`; image **`sha256:bd0a13c97c16c65ba255ac81361b4be233a8352584436c20ad31ae4f47d8b5ff`**. CLI upload receipt and provider `cliMessage` bind full original SHA/tree/archive checksum. This is frozen-source/operator upload provenance, not a Git-connected provider checkout claim. |
| Backend gates before frontend | QA `/health` 200; both real tester JWTs can read `/auth/me`, Library, Currently Playing and all three round endpoints. Direct runtime-role new-table reads pass. Anonymous owner APIs 401 and `/e2e/reset` 404. Retired/disabled Steam assertions pass before any frontend deployment. |
| Vercel frontend | **`dpl_6mofndeNe7mF6DgZ6FhjmkpvUVSb`**, READY; immutable deployment `game-library-qa-piyvnal4p-bar-book.vercel.app`, QA project/team verified. First built with **`--prod --skip-domain`**, leaving the stable QA alias on the old deployment until source/READY/backend checks passed. |
| Frontend provenance | Raw Vercel deployment API confirms `releaseCommit=5e06c2529794186b8d7935ce0606f847d906961a`, `releaseTree=ba7b81cf451ee4f3df5af8802be063f5f961da49`, `releaseArchiveSha256=3f5b2b51ee6637a4b30bd3ca253ba0c440ea4ca7b5cdde921c68f1573385db03`, source CLI, correct project, Git source null. Uploaded-source fingerprints for original `main.ts` and `app.routes.ts` match the clean original bytes. The normalized MCP deployment response omitted custom metadata; raw authenticated API supplied it. Provider source listing was partial (185 omitted files); only the selected listed fingerprints, not a complete remote-tree comparison, are claimed. |
| QA URL/promotion | Assigned **only** `game-library-qa-web.vercel.app` to the new READY deployment. Final alias readback names `dpl_6mofndeNe7mF6DgZ6FhjmkpvUVSb`; previous deployment `dpl_HECWF8QDKKsTnY85rEs16ANfrvxB` is retained as history, and its historical source SHA remains **unknown**. No other project/domain was promoted. |
| Served frontend | Stable QA URL returns actual Angular HTML 200 without a login redirect; serves **`main-AKNVNO2N.js`**, SHA-256 **`579ea4ccc5427e3e219388befe3d58bfaa9c77ef709d68089749479550c35526`**. Bundle checks confirm exact QA API/Auth origins, E2E off, publishable-key configuration, no literal server-key credential/development Auth origin, original recovery code, no experimental boundary. Existing no-referrer header remains. HTTP success alone is not the source-provenance evidence. |

The initial immutable-URL HTTP probe followed existing Vercel protection to its
login page; that resulting 200/Next.js HTML was **not** counted as application health.
No protection bypass was created and no protection setting was weakened. Actual
artifact/QA integration checks used the verified stable QA alias after its explicit
assignment. A pre-upload Vercel dry-run also revealed local migration-build outputs
in its file set; before deploying, made a **fresh source-only extraction of the same
archive**, not a source/config change. Final frontend dry-run: **608 files / 6,943,292
bytes**, no bin/obj or experimental boundary. No generated migration/build artifact
or private operator receipt was uploaded as frontend source.

Final Railway readback retains one replica, original limits/port/Dockerfile/drain,
no staged changes and no new resources. Safe flags remain exactly as preflight:
SecureLinking=false; existing SteamIntegration=true unchanged; E2E flags false,
SteamLinking override absent/default-off; uploads=false; cleanup opt-out=true.
No runtime secret, Auth policy, email template, redirect allowlist, privacy setting,
Steam configuration or paid resource was changed.

### Focused hosted non-recovery validation — PASS within stated scope

Used the two previously designated QA testers, existing Keychain bindings and real
QA bearer validation. Passwords/tokens stayed in process memory or the normal SDK's
ephemeral test-browser storage, never report/command arguments/trace/HAR output.
No E2E reset/test-auth helper was enabled or used to authenticate hosted tests.

| Focused check | Hosted evidence |
| --- | --- |
| Existing data/auth/isolation | Real password sign-in, session reload, logout/re-sign-in and bearer API reads pass. Library A remains 131 entries; B was empty before bounded fixtures. A cannot exclude/select/log B's game (404); no B fixture leaks into A. Final fingerprints of all 11 original tables match pre-release after excluding only the newly created fixture rows and new exclusion column. |
| Currently Playing | Select VideoGame and BoardGame independently, replace only VideoGame, GET/reload Home preserves both; active selections excluded from draws. No automatic play logs or status changes. |
| Picker states | Distinct SUCCESS, NO_CANDIDATES and ALL_ALREADY_SHOWN observed through real API; shown IDs prevent repeats without relaxation/reset. |
| Persistent rounds | All/VideoGames/BoardGames retain independent rounds. Filter edit preserves history/shown IDs while clearing proposal/outcome; active-mode reset retains filters and leaves other modes unchanged. Hosted browser Another/history survives reload and logout/sign-in on desktop and emulated mobile. |
| Exclusions/staleness | Manual exclude prevents selection (409), recovery reports unavailable proposal with history/shown IDs intact; re-include works. Completed VideoGame is independently ineligible and progress normalizes to 100; moving fixture to Wishlist clears status/progress, preserves Platforms and rejects selection. These are API-level stale-state checks, not a claim of every two-tab/delete variant. |
| Play logging | API create/edit preserves game/CreatedAt and slots. Desktop Home opens the correct BoardGame dialog, Cancel writes nothing, explicit save creates **exactly one** 20-minute log and refetches success. Mobile Cancel writes nothing. No Picker Log Play control. Play Log viewing/navigation works. |
| Manage search / filtered update | Hosted desktop/mobile case-insensitive substring search, no-results and Clear pass. Additional desktop filtered Edit updates one marked fixture title then restores it; both saves acknowledge 200 and all other fields remain unchanged. No deletion performed. |
| Navigation / passwords | Real desktop/mobile hidden-by-default Sign in Show/Hide and explicit sign-in pass. Manage→catalog Back, direct Platforms→Manage fallback, desktop non-redundant Play Log Back and mobile Home fallback pass. This does not substitute for actually installed-PWA/OS navigation validation. |
| Steam retirement / disabled v2 | Three legacy endpoints return 410/STEAM_LINKING_RETIRED without provider redirect/proof cookie. Status linkAvailable=false; valid JWT+QA Origin/JSON v2 request returns 503/LINK_UNAVAILABLE; anonymous owner operation 401; empty callback returns shipped fixed **303** failure redirect. No real Steam initiation/import/unlink or link-data mutation. Final Steam account/link-request digests match baseline. |

Private receipts record **8 focused API groups PASS**, **5 desktop +5 mobile-emulated
browser groups PASS**, plus **filtered fixture update/restore PASS**. Main browser smoke
intercepted/prohibited recovery request/verification endpoints. **Zero recovery
emails, real links, code exchanges, password updates or recovery flows were tested.**
These are focused hosted acceptance checks, not a repeat of full CI/backend suites.
The original five existing CI checks were re-read only, never rerun.

Bounded retained test data, **only in initially empty tester B's Library**:
one marked Platform, two VideoGames, two BoardGames, one API-created play log and
one Home-created play log; two slots and three round rows. Prefix:
`QA 5e06c25 release smoke 2026-11-26`. Private fixture IDs/progress receipts are in
the execution artifact directory. **No existing or fixture data was deleted.**
Final totals: 135 games/entries, 133 platform associations, two Platforms, three
Play Logs, two Libraries; original 131 games/entries, original private metadata,
existing Steam link and legacy rows preserved. No hidden cleanup/reset was run.

### Test-script repairs and actual remote state

Dependent steps were stopped on assertions; corrections were confined to private
operator smoke scripts, never application code, grants or provider settings:

- Backend gate initially expected 302 and case-sensitive response-header keys.
  Source/read-only diagnostics established the shipped fixed 303 and normalized
  header handling. Corrected the expectation and reran the affected gate **before**
  deploying the frontend; no application failure or redeploy needed.
- Hosted browser fixture initially assumed the empty-Library Add link would exist
  in a populated Library; changed to the real Manage catalog navigation. Another
  locator used exact `getByLabel` rather than the exposed Mode combobox, and mobile
  needed to await round readiness before deciding whether Start over existed.
  Read-only UI/API diagnostics established these causes; no Picker mutation had
  occurred before those failed expectations. Resumed from recorded progress,
  skipping successful desktop/log-write steps and preserving assertions.
- Reconciled actual logs/slots before resumption: exactly one successful Home
  save, no duplicate, slots unchanged. The final browser receipt aggregates the
  resumed checks, **not a claimed first-attempt uninterrupted/zero-flake run**.
  Successful final browser logout observed; no global session/JWT revocation claim.

Final remote state: backend SUCCESS/running at the deployment/image above; stable
frontend alias on the verified READY original-source deployment; schema head is
the reviewed third migration (15 total); limited grants verified; QA health 200.
No database rollback/Down/reset, broader grant, unreviewed code repair or alias
rollback. Experimental branch's **24 file fingerprints are unchanged** from the
pre-execution receipt; clean original detached worktree remains clean. Only this
existing report was edited in the experimental working tree; no commit or push.

### Remaining checks / operator handoff

- **GL-08: DEPLOYED, NOT OPERATIONALLY VALIDATED.** Latest read-only QA Auth dry-run
  still shows the approved QA Site URL, root-only additional redirect entry,
  signup off and email confirmations on; `wrote:false`. Explicit `/reset-password`
  additional entry remains absent and was not changed. Saved template/SMTP/CAPTCHA,
  real delivery, effective hosted redirect, recovery/session cleanup and ordinary
  session preservation through a real recovery flow remain **pending**. Same-origin
  upstream behavior is not treated as deployed-version/real-flow evidence.
- **Provider-native privacy: unresolved, QA pre-exposure gate explicitly waived
  for this deployment only.** The earlier URL/search retention findings remain.
  Neither a safe-logging PASS nor production approval is implied. No provider was
  contacted for support and no privacy/observability control was altered.
- **Actually installed PWA / old installed shell update / physical-device OS Back**
  remain pending; mobile browser emulation/new online contexts do not establish
  those outcomes. Hosted registration/recovery password controls, every two-tab
  staleness/deletion variant and deletion CRUD were not separately exercised here.
- Owner may now review the QA release and retained marked fixture data. Any cleanup,
  additional recovery email/real-link test, Auth configuration change, production
  rollout or experimental-branch publication requires separate authorization.
  Do not rerun fixture creation blindly against the now-populated test Library.

**Outcome: original candidate deployed to QA under the explicit QA-only exception;
focused non-recovery validation passed; overall operational validation remains
incomplete.** No production/Steam modification, new paid resource, secret exposure,
remote CI, experimental publication or push. **Stopped for review.**

## QA recovery logging investigation — synthetic probe / INCONCLUSIVE (2026-11-26 UTC)

**Outcome:** the probe requests were identified in both hosting request streams,
but **no query-marker retention was confirmed in the returned fields**. This is
**not** proof of native non-retention, a privacy-gate PASS, operational GL-08
validation or production approval. Full Vercel Search Params and provider-internal
logs/deletion remain unverified. No settings were changed or recovery email sent.

### Exact scope and smallest probe

Fresh readbacks immediately before probing confirmed the stable QA Vercel alias
still points to `dpl_6mofndeNe7mF6DgZ6FhjmkpvUVSb` in the recorded QA project/team,
and Railway QA environment/service still runs SUCCESS
`60fb3ebf-e089-4a35-b22e-dd138babbd5d`. No old deployment or experimental code was
used. Vercel's `production` deployment label below is **inside the QA-only project**;
Supabase's `production` CLI label means the main branch of **QA ref
`yqngxhryzklrhhryzzoi`**, not the application's production environment.

Generated one unique, explicitly noncredential marker:

```text
NOT-A-CREDENTIAL__QA-LOG-PROBE__944bc2cf-2f7d-44bd-814a-ed9e27f54a48__INVALID
```

It is an inert diagnostic label with a UUID for uniqueness, **not** an Auth-issued
code, token, JWT, password, verifier or token hash. It was supplied only as custom
`qa_log_probe`, never as `code`, `token`, `state`, `token_hash` or Authorization.
Exactly **two** HTTP-only GETs, no retries:

| QA request | Receipt / nonsecret correlation |
| --- | --- |
| `https://game-library-qa-web.vercel.app/reset-password?qa_log_probe=<marker>` | Local request began `16:08:59.632658Z`; HTTP 200, actual HTML, cache HIT, no redirect, no-referrer. `x-vercel-id=iad1::mtrb5-1795709340173-bd14bf27bc2c`; corresponding CDN `requestId=mtrb5-1795709340173-bd14bf27bc2c`. |
| `https://game-library-qa-api-qa.up.railway.app/health?qa_log_probe=<marker>` | Local request began `16:09:00.115317Z`; HTTP 200 JSON, no redirect. `x-railway-request-id=oJKfxj4pQ1eIVOA3U79b0g`. This is a harmless API logging comparison, **not** a recovery endpoint or an actual leg of the recovery chain. |

Client used no cookie jar, Authorization, Referer, request body, browser/JavaScript,
service worker, SDK, account address or credentials. Redirect following was disabled;
only response hashes/selected nonsecret headers were saved, not bodies. No request
was made to the Supabase project gateway/Auth endpoints, no link generated, no
verification/code exchange, login, password update or email initiation. No asset
subrequests or client analytics were executed. The marker was not put into a path
or header, so a query match would not be confused with those sources.

### Actually observable logs and limitations

Fixed observation interval **`2026-11-26T16:08:50Z`–`16:10:00Z`**; later readbacks
queried that same interval without resending probes. Nonsecret request IDs, not
timestamp coincidence alone, identified the two hosting records.

| Layer / read surface | Observed evidence | What it does not establish |
| --- | --- | --- |
| **Vercel CDN requests**, official CLI **66.2.0** `logs requests`, explicit QA project/team/deployment/environment/window | Exactly one correlated GET 200/HIT at `16:09:00.173Z`, correct deployment, `requestPath=/reset-password`. No marker in any returned record field. Summary: `recordsReturned=1`, `hasMore=false`, `excludedIntervals=[]`. | Returned schema has **no query/Search Params field**. A path-only projection is not evidence that the underlying request metadata excludes queries. No cache MISS, redirect, noncanonical callback or function request was tested. |
| **Vercel application/runtime output**, scoped MCP `get_runtime_logs` | Marker search returned no logs in the same interval. | Function/daemon output is not the CDN detail stream. This static HTTP-only request need not invoke a function, and no browser console/analytics behavior was exercised. |
| **Railway native HTTP proxy stream**, scoped deployment/environment, exact `@requestId` | One GET 200 at `16:09:00.535490877Z`, `path=/health`; path contains no query or marker. Only timestamp/status/method/path-presence booleans retained; no IP/UA/other raw record exported. | The MCP response exposes path/status/timing and ancillary fields, not all internal diagnostics. A single health request cannot establish every route/error/trace behavior. Recovery does not normally traverse this API. |
| **Railway application stdout/stderr**, `deploy` stream | Exact-marker filter: 0 rows. A separate bounded, unfiltered read: 0 rows, below 100-row cap. | An empty interval is not evidence that errors or other code paths never log URLs. Original source `appsettings.json` suppresses Hosting.Diagnostics and sets ASP.NET Core Warning; this explains the lack of routine request output but is not a provider redaction control. |
| **QA Supabase gateway, Auth and Auth-audit external logs**, official local CLI **3.1.0**, explicit `--remote=yqngxhryzklrhhryzzoi` | Read-only ClickHouse aggregate searched message plus all log attributes across `edge_logs`, `auth_logs`, `auth_audit_logs` in the fixed interval. Query succeeded: **0 source events / 0 marker matches**. No raw event or private identifier returned. | No Supabase probe was sent: these zeroes do **not test** recovery request, verification query, PKCE exchange, audit payload or body retention. Source discovery describes capability, not proof that a particular event would be recorded. Dev-scoped MCP was not used as QA evidence. |
| **Vercel full dashboard request details / native Search Params** | Not observed. Browser tool failed before navigation because its configured browser executable was unavailable. CLI request schema lacks this detail; no browser installation, login/protection change or undocumented endpoint was attempted. | Documented Search Params may retain query values even when CLI `requestPath` has none. This missing evidence remains material. |
| **Drains / client telemetry / internal edge, WAF, traces, SMTP and mailbox logs** | Fresh QA Vercel drain readback is `[]`. No client telemetry was executed. Other provider-internal streams, SMTP/mailbox and downstream destinations were not inspected. | No drains means no configured Vercel drain export, **not** no native collection. Browser telemetry IDs/settings alone do not prove actual instrumentation or safe payloads. No internal retention/deletion certification. |

The first Vercel lookup used the full `x-vercel-id` as `requestId` and returned
zero. That was a **correlation-format mismatch**, not a non-retention finding.
A bounded host/path lookup found the record; an exact lookup using its normalized
request ID then confirmed it with complete pagination. No extra probe was sent.

**Confirmed sensitive/query exposure count in this investigation: zero.** The
marker itself is nonsensitive. Earlier findings about documented query-capable
fields remain risks, not a claim that this probe observed their values. Only one
custom key was tested; different key names, errors and real verification/callback
requests can behave differently. Missing fields/search matches can result from
projection, source selection, capture, access, sampling, ingest delay or retention.
Client URL scrubbing runs **after** the incoming edge request and cannot remove
what the hosting provider already received; no-referrer addresses another hop.

### Supported controls, retention/deletion, permissions and cost

Because no query exposure was confirmed, there is no justified exposure-specific
remediation claim. The following are **documented options and unresolved controls
for the remaining risk**, not changes made or a recommendation to purchase them.
Prices are published USD references, not a quote or authorization.

| Layer | Pre-retention control / boundary | Retention, deletion, access and cost |
| --- | --- | --- |
| **Vercel native request metadata** | No supported selective **native pre-ingestion query redaction/exclusion** was established in the reviewed official docs. Web Analytics `beforeSend`, middleware rewrites, browser scrubbing, log search filters and drain filters must not be represented as native redaction. | Fresh authenticated team API: **Hobby**, caller OWNER. Official visible runtime window is **1h**; basic Observability retention is **12h** on Hobby (different data product). Published Pro runtime 1d / Enterprise 3d / Plus 30d. Docs say upgrading reveals older logs, so visible expiry is **not proof of physical deletion**. No supported per-entry native deletion or configurable native purge was established; seek written support/privacy confirmation of all stored copies, retention/backups and any deletion process. No verified redaction upgrade or price exists to quote. |
| **Vercel export / optional Plus** | Drains support source/environment/path-prefix sampling and OData exclusion **before export**, not proof of pre-native-storage exclusion. Filtering out callback records can protect the destination only; receiver-side redaction protects only that receiver's storage. Include all recognized callback variants if ever designed. | Current drain count 0. Drains need Pro/Enterprise and management permission; owner can authorize plan/settings changes. Published Pro base **$20/month** (one deploying seat), drains **$0.50 per uncompressed billed GB**, plus destination costs. Plus **$1.20/million events**, owner-managed, extends retention to 30d; **not a privacy remedy**. No paid feature enabled. Free Pro Viewer cannot view log/observability data; request a role actually permitted to read logs, not just deployment viewing. |
| **Railway app output / native proxy** | Do not emit full URLs/query/body/credentials into stdout, exception logs or app-supplied OTel attributes; application-side omission/redaction occurs before Railway captures output. It does not alter native proxy logging. This probe's proxy path omitted query. | Official docs list visible Free 3d, Trial/Hobby 7d, Pro 30d, Enterprise up to 90d. Separately, a public reply attributed to **Railway** states HTTP logs/traces exclude query parameters, underlying logs persist **up to 90d**, plan windows are read access, and individual entries cannot be redacted/deleted early or their stored-field policy changed. This supports the observation but is **not a QA-specific contract/all-internal-layer attestation**. Current workspace plan not established. Existing caller successfully read scoped logs; QA-project/environment log access is needed, and restricted-environment RBAC may further constrain access. No native paid query-redaction feature or price established. App sanitation needs code-review/deploy permission and ordinary development/hosting cost, not a new paid logger. No such change made. |
| **Browser analytics** | Supported Vercel Web Analytics `beforeSend` can strip query values or return null for sensitive routes **before that analytics event is sent**. Preserve early callback scrubbing and no-referrer as separate defenses. | This probe did not run analytics. SDK hook has no separately documented redaction fee, but implementation/deployment and any analytics plan/usage apply. It cannot erase native request logs or existing events. No analytics change made. |
| **QA Supabase gateway/Auth/audit** | Official gateway schema includes `request.url`, `request.search`, path and Referer. Authorization not being in the documented header allowlist does not prove URL/body/internal redaction. No supported all-layer hosted pre-retention query/body exclusion was established. The Auth **Write audit logs to database** toggle only governs the optional database copy, **not external Auth/audit/gateway logs**. | External visible retention: Free 1d / Pro 7d / Team 28d / Enterprise 90d; actual QA plan and physical/internal deletion schedule not established. Read permissions: CLI lists `analytics_logs_read`, `projects_read`, and appropriate branch-read scope; `project_admin_read` optional. Existing CLI authorization sufficed; no new token requested. Setting changes require appropriately scoped admin/owner authorization. No per-event native purge verified; ask provider, do not DELETE managed `auth.*` rows. Optional Pro+ drains cost **$0.0822/hour (~$60/month) per drain + $0.20/million events (rounded packages) + egress + destination**, outside spend cap; they export, not sanitize native retention. Log ingest/query usage pricing is in a documented soft-launch grace period with org-date caveats; no blanket free-use guarantee. No drain or upgrade recommended as a privacy fix. |

Railway support references below explicitly distinguish the query window from
underlying storage. Vercel's community thread contains a **user-relayed Support
Agent statement**, not staff confirmation, that native selective redaction is
unsupported across plans; use it only as a question for Vercel, not a binding
guarantee. Do not infer safe deletion from plan downgrade, deployment removal,
disabled Plus, removed drains, private mode, expired codes or an empty search.

Primary references checked during this investigation:

- [Vercel CLI log sources/schema](https://vercel.com/docs/cli/logs),
  [Runtime Logs / Search Params / retention](https://vercel.com/docs/logs/runtime),
  [Observability Plus](https://vercel.com/docs/observability/observability-plus),
  [Pro pricing](https://vercel.com/docs/plans/pro-plan),
  [RBAC](https://vercel.com/docs/rbac/access-roles).
- [Vercel drains/cost](https://vercel.com/docs/drains),
  [drain schema/filter boundary](https://vercel.com/docs/drains/reference/logs),
  [analytics pre-send redaction](https://vercel.com/docs/analytics/redacting-sensitive-data).
- [Railway logs/filter syntax/retention](https://docs.railway.com/guides/logs),
  [security/retention/access](https://docs.railway.com/enterprise/security).
  Supplemental public provider replies:
  [query exclusion and underlying retention](https://station.railway.com/questions/oauth-callback-authorization-codes-in-in-19b5b238),
  [no field redaction or early deletion](https://station.railway.com/questions/http-log-privacy-native-ipv6-edge-rules-bcbfd2ee).
- [Supabase log fields](https://supabase.com/docs/guides/observability/log-field-reference),
  [bounded ClickHouse log queries](https://supabase.com/docs/guides/observability/advanced-log-filtering),
  [retention](https://supabase.com/docs/guides/observability/logs),
  [audit storage toggle](https://supabase.com/docs/guides/auth/audit-logs),
  [drain costs](https://supabase.com/docs/guides/platform/manage-your-usage/log-drains),
  [usage-pricing grace period](https://supabase.com/changelog/50925-logs-usage-based-pricing).
- Supplemental, **not authoritative confirmation**:
  [Vercel community redaction question](https://community.vercel.com/t/exclude-oauth-callback-query-parameters-from-runtime-logs-before-storage-hobby/51106).

### Recommended next action and controlled real-email test — NOT AUTHORIZED/NOT RUN

1. **First close visibility:** have an authorized operator inspect the existing
   Vercel record's **Search Params** in the native Logs detail panel, using the
   nonsecret timestamp/request ID above before the visible window expires. Record
   only whether the exact synthetic marker is present and in which field; do not
   export other request details. No extra request is necessary. Obtain provider
   confirmation for native incoming-query/body handling, internal/security traces,
   storage/deletion/backups, access/subprocessors and any plan-specific control.
   Read-only CLI access does not replace missing detail-panel evidence.
2. Keep **GL-08 deployed / not operationally validated**, privacy gate unresolved,
   QA-only risk exception unchanged and no production approval. If no complete
   pre-retention control is available, the operator must explicitly accept that
   residual risk for a real QA test or review a separately specified alternative.
   Do not buy drains/Plus as an assumed fix, change callback architecture, disable
   authentication or deploy the experimental branch as part of this investigation.
3. For a future test, require explicit operator designation of a **disposable
   QA-only account/address** and control of its mailbox; **do not choose either
   existing tester address implicitly**. Account creation/setup, if needed, is a
   separately approved action. Confirm SMTP/template/effective redirect and any
   security-notification emails read-only first. Obtain separate authorization for
   **one recovery email request**, password update and account/session cleanup,
   plus any necessary disposable-account setup; no automatic resend or admin
   generate-link shortcut. Do not promise exactly one total email if password-change
   notifications or mail-scanner behavior can generate additional events.
4. Pre-arm bounded QA log reads and confirm the same deployment IDs. In a fresh,
   controlled browser profile on the stable QA origin, initiate Forgot password
   once, retain that profile's normal SDK PKCE state, and have the operator open
   the received link in that **same profile/browser**. Disable mailbox click-tracking
   or link previews only through a separately approved mail configuration action;
   otherwise record their behavior as a limitation. Do not forward/copy a live link
   into chat, issue, screenshots, CLI arguments, trace, HAR or persistent receipts.
5. Observe delivery and the actual verify→QA `/reset-password`→PKCE exchange chain;
   record only sanitized origins/pathnames, statuses, UTC and request IDs. Confirm
   early URL cleanup, no sensitive UI/console/analytics/referrer payloads, password
   update and restricted recovery authority. Correlate gateway/Auth/audit/Vercel
   detail/application logs using IDs; inspect secrets only in authorized transient
   memory and report field-presence booleans, never their values. PKCE/single-use
   limits do not excuse storing sensitive callback or email verification material.
6. Verify success/failure/abandonment cleanup within the approved GL-08 semantics,
   ordinary-session behavior, then normal sign-in with the updated disposable
   account. A single successful flow does not cover expired links, second-browser
   failures, every logout-failure branch or installed-PWA behavior; authorize those
   separately. Do not replay a live callback copied from logs. If a failure occurs,
   stop, reconcile actual account/session state, and request permission before any
   resend. Remote revocation is not proven by local storage cleanup; JWTs may remain
   valid until expiry. Cleanup/account deletion/log-purge requests are separate
   authorized operations, never an assumption that all retained copies disappear.

Private artifacts in the existing execution directory: `logging_probe.py`,
`logging-probe.json`, `logging_readback.py`, `logging-sanitized-readback.json`.
They contain only the synthetic receipt and sanitized readbacks, not raw user logs,
mailbox data or credentials. No application source, dependencies, database schema,
data, provider configuration, Steam state or deployment was changed. Experimental
work remains preserved. **Stopped for review; no real email or settings change.**

## Authorized QA deployment confirmation — already complete; NO REDEPLOY (2026-11-26 16:20 UTC)

The operator reaffirmed the **existing QA-only recovery privacy exception** and
requested read-only reconciliation first. It remains in effect; privacy evidence
is **not** a new deployment prerequisite. No new synthetic probe was required or
sent. The already-deployed original candidate and database match the authorized
state, so **no redeploy, migration or GRANT was executed**.

### Fresh read-only deployment and database evidence

| Check | Confirmed current QA state |
| --- | --- |
| Pinned SHA, both services | **`5e06c2529794186b8d7935ce0606f847d906961a`**, original candidate including GL-08. Tree `ba7b81cf451ee4f3df5af8802be063f5f961da49`; frozen archive SHA-256 `3f5b2b51ee6637a4b30bd3ca253ba0c440ea4ca7b5cdde921c68f1573385db03`. |
| Backend identity/provenance | Explicit Railway QA project `98f96e6c-071e-4732-a067-26523989607f`, environment `0bd20cd5-1cd4-437c-9e66-8881f7983804`, service `a71ae868-726b-4f7a-8910-09c1887140c1`. Active deployment **`60fb3ebf-e089-4a35-b22e-dd138babbd5d`**, SUCCESS, not stopped, no staged changes. Fresh provider metadata repeats full pinned SHA/tree/archive; image remains **`sha256:bd0a13c97c16c65ba255ac81361b4be233a8352584436c20ad31ae4f47d8b5ff`**. |
| Frontend identity/provenance | Stable QA alias `game-library-qa-web.vercel.app` remains on **`dpl_6mofndeNe7mF6DgZ6FhjmkpvUVSb`**. Fresh authenticated raw deployment GET confirms correct QA project/team, READY, and matching `releaseCommit`, `releaseTree`, `releaseArchiveSha256`. Source CLI/Git source null; no Git-connected checkout claim. |
| Provenance boundary | Source SHA verification uses the retained frozen-source upload receipt plus current provider metadata and unchanged deployed artifact identities, not an inference from health or an embedded runtime Git API. Earlier selected uploaded-source comparisons remain in the execution receipt. Historical predecessor frontend SHA is still unknown. |
| QA database primary | Direct verify-full connection to the reviewed QA endpoint/database, **read-only enforced**. History matches **all 15 migration IDs from the pinned source**, with ProductVersion `10.0.11`; no unexpected or pending candidate migration. Latest three: `20261125053304_AddCurrentlyPlayingSlots`, `20261125151437_AddPickerRounds`, `20261125190122_AddManualPickerExclusion`. |
| Grants / schema | Both new tables retain exact runtime ACL **`arw` = SELECT/INSERT/UPDATE**. Effective DELETE/TRUNCATE/REFERENCES/TRIGGER false; constraints validated. `library_entries.is_excluded_from_picker` is boolean, NOT NULL, default false. Read-only runtime-role reads succeed: two slot rows and three round rows. No grant was broadened or reapplied. |
| Fresh non-recovery HTTP checks | QA API `/health` 200; stable frontend actual Angular HTML 200 without redirect; `main-AKNVNO2N.js` SHA-256 still **`579ea4ccc5427e3e219388befe3d58bfaa9c77ef709d68089749479550c35526`**. Anonymous `/auth/me`, `/currently-playing`, `/random-picker/rounds/All` each 401. No query-bearing request, SDK/Auth call or new fixture mutation. |
| Safe flags | Fresh QA-only variable readback: SecureLinking=false, E2E Auth/Steam=false, uploads=false, cleanup opt-out=true. Existing SteamIntegration=true remains unchanged for imports; this is **not** new Steam activation. Previously verified legacy retirement and shipped hard-false v2 readiness remain part of the deployment receipt. No Steam action performed. |

Database reconciliation completed at **`2026-11-26T16:20:29.566262Z`**; sanitized
private receipt `deployment-confirmation-db-162029.json` in the existing execution
artifact directory. No user rows/credentials were printed. No schema, Auth,
logging, provider configuration, deployment alias or production resource changed.

### Smoke receipt and outstanding manual validation

Re-read existing successful receipts for **these exact unchanged deployments**:

- `api-smoke-full.json`: **8 focused API groups PASS** — real authentication/auth
  fences, two-user isolation, bounded fixtures, distinct Picker outcomes,
  independent persisted rounds, staleness/exclusions, slots and manual logging.
- `browser-smoke.json`: **5 desktop + 5 mobile-emulated groups PASS** — sign-in,
  password visibility, restored slots, Home log/cancel, Manage search, contextual
  navigation and Picker reload/logout/sign-in recovery.
- `filtered-edit-smoke.json`: **filtered fixture edit/restore PASS**, preserving
  other fields. Prior original-data fingerprint preservation is recorded above.

These are **retained deployment smoke results**, not a new uninterrupted rerun.
The documented smoke-script corrections/resumption remain part of the receipt;
no new fixture creation, log save or Picker mutation was repeated. Original five
green CI jobs were **not rerun**. Only the fresh read-only checks above were added.

**Still pending, not blocking the already-authorized QA deployment:** recovery
privacy verification, real-email delivery, effective hosted recovery redirects,
real recovery/password/session cleanup, and actually installed-PWA/old-shell
update/physical-device navigation validation. **GL-08: deployed, not operationally
validated.** The QA exception is not a privacy PASS or production approval.

Uncommitted experimental work remains separate and preserved; no commit/push,
reset/clean, CI rerun, recovery email, real recovery link, logging-setting change,
production operation or Steam enablement. **Authorized deployment is already
complete; no further remote writes required. Stopped for review.**
