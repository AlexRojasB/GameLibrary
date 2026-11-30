# Steam v2 disabled — QA deployment receipt

Execution: **2026-11-25 UTC**. Deployment succeeded; authenticated functional
acceptance is **BLOCKED**, not passed. This receipt records the owner's separately
authorized QA rollout, not Steam v2 activation or production approval.

## Authorization and source

The owner accepted QA downtime, possible loss of all existing QA data and manual
repair/roll-forward. Full backup, isolated restore, immutable rollback image and
registry publication requirements were waived **for this QA rollout only**.
No reset, deliberate data deletion, production change, plan upgrade, new paid
resource, successful-CI rerun, linking activation or BuildReady bypass was allowed.

- Source: `1433cc5990b52839c28856061365b33b38d16419`.
- Tree: `fe6ebf808d7c0c6451711b6047f1e5366eca317f`.
- Frozen `git archive` SHA-256:
  `e2634b33036456b240823439dde68a2ad883a0c0beefc75987756d7060dc89a7`.
- Both provider builds used that frozen source, not the dirty working checkout.
  Application source was not changed. These are new provider-built artifacts,
  **not** the previously verified local image `sha256:9dd3…`.

## Retirement and migration

- Existing Railway QA project `98f96e6c-071e-4732-a067-26523989607f`, environment
  `0bd20cd5-1cd4-437c-9e66-8881f7983804`, service
  `a71ae868-726b-4f7a-8910-09c1887140c1`; one service/environment, one replica/region,
  one public API domain; no Git/image source auto-deployment configured.
- Removed serving legacy deployment `71864044-331f-4fb1-90a3-48462f739aac` before
  migration/new deployment. All five historical deployments were REMOVED.
  No mixed legacy/new serving window. Historical images remain forbidden manual
  redeploy/rollback choices; no claim that an administrator cannot deliberately
  redeploy them. No historical build was revived.
- At **04:41:17.947 UTC**, a bounded primary transaction acquired SHARE locks on
  Libraries, Steam accounts and requests before a fresh reconciliation read.
  Runtime sessions, prepared transactions and other active client transactions
  were all zero. This followed platform removal, not merely a timer/quiet log.
- Exact Neon target verified: `super-fire-30188358` /
  `br-muddy-base-be5m73fj` / `ep-wispy-cherry-beqkq4cc` / `neondb`, direct writable
  primary, PostgreSQL 18.7, migration role `neondb_owner`.
- Applied only reviewed EF migration
  `20261124041656_AddSteamSecureLinkTransactions` after
  `20261029134813_AddCoverUploads`, in a transaction through Neon SQL tooling.
  Review script SHA-256:
  `f9a02ed039a988eb275a1af7b2a946861f066fc380e1bcaf5fcee0cc7b315122`.
  EF history: 11 to 12. Verified seven new columns, all five named v2 constraints
  validated and both new indexes valid/ready. Legacy rows remained version 1 with
  no fabricated v2 metadata; outstanding v2 rows: zero. No invalidation was needed.
- Applied only `GRANT UPDATE(cancelled_at) ON public.steam_link_requests TO
  game_library_qa_runtime`. Verified no blanket request UPDATE, account UPDATE,
  runtime migration-history SELECT or schema CREATE privilege.
- All eleven pre-existing application-table fingerprints matched before/after
  migration and after deployments/probes. Request comparison used original fields,
  excluding the seven additive columns. No pre-existing data was changed.

## Deployed revisions

| Component | Result |
| --- | --- |
| Railway API | `f7b02c2f-f4b4-4b57-aa81-1377c5f294e1`, SUCCESS |
| Railway image | `sha256:00def45e2507f8c8db493451387cef39dc9824991e2dbfcba3c659969ce6952e` |
| API source binding | Frozen source archive plus deployment `cliMessage` with full source SHA |
| Vercel frontend | `dpl_HECWF8QDKKsTnY85rEs16ANfrvxB`, READY, promoted in the existing QA-only project |
| Vercel source binding | API metadata matches full source commit, tree and archive checksum |
| QA UI | `https://game-library-qa-web.vercel.app` |
| QA API | `https://game-library-qa-api-qa.up.railway.app` |

Vercel project `prj_gBLe18G6bC37dxQWiJk4pjDrSrzK`, existing workspace
`team_06vOR8VzjmIVJfhtgodwg1wL`. Its `production` target is this **QA-only project**,
not application production. No other Vercel project was modified. Direct deployment
URLs retain existing Vercel authentication protection; it was not disabled/bypassed.
The stable QA alias was checked after promotion.

Backend retained Noble/glibc linux/amd64, pinned .NET 10 bases, non-root entrypoint,
0.5 CPU / 500,000,000-byte cap, one replica, no predeploy/startup migration.
`SteamIntegration__SecureLinkingEnabled=false`, unchanged `BuildReady=false`, all
existing E2E flags false, uploads false and cleanup opt-out true were verified.
Existing provider configuration/sealed secrets were preserved, not printed/replaced.
Hobby was retained; no registry publication or new hosted resource was performed.
Provider builds/service usage remain subject to the existing subscriptions.

## Hosted verification and concrete blocker

**PASS:** API health 200; all three legacy tombstones 410 with constant
`STEAM_LINKING_RETIRED`; no proof cookies; private/no-store Steam responses; v2
callback 303 to the fixed failure URL. All four v2 owner operations and catalog,
preview/import/unlink reject anonymous callers with 401. Exact-origin credentialed
v2 CORS preflight returned 204. These are boundary checks, not authenticated
catalog/import/unlink success or authenticated 503 evidence.

**PASS:** stable frontend root and SPA fallbacks return the new Angular shell with
`frame-ancestors 'none'`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`.
Served bundle contains the exact QA API/Auth origins, E2E disabled and unavailable
linking UI; no development Auth origin. Latest schema check at **04:49:57.953 UTC**
confirmed history 12, five validated v2 checks, zero outstanding v2/prepared rows
and the minimum unlink privilege. Preservation recheck after probes passed.

**BLOCKED / NOT RUN:** authenticated catalog CRUD, two-user isolation, authenticated
disabled-v2 503 checks and preview/import/unlink functional smoke. QA Auth settings
confirm public signup and anonymous sign-in disabled; no disposable QA login binding
is configured. Available Supabase MCP targets development, not QA, and was not used
to mutate it. No owner login, signing-key extraction, fake JWT, E2E switch, Auth
configuration relaxation or manufactured Steam link was used to bypass the blocker.

To finish: owner supplies private login bindings for disposable confirmed QA test
accounts (two for isolation), outside chat/Git. Successful real Steam import/unlink
also needs an explicitly approved disposable tester link/provider fixture; without
it only unlinked/fail-closed behavior can be verified. Do not activate v2 to obtain
that fixture. No new rollout/registry/backup preparation campaign is needed.

QA currently serves **only the new disabled build**; the deployments did not fail.
Authenticated acceptance remains incomplete. On an actual regression, take this
QA API offline and repair/roll forward; never restore a legacy-capable public build.

Local command corrections were pre-deployment tooling errors: Railway required
an explicit path with `--path-as-root`; Vercel required repository-root upload for
the existing `src/frontend` root setting. Both were corrected without source changes.
No CI job was rerun. Private local build/probe receipts are retained outside the
repository; no credentials, identities, raw callback material or data are in this receipt.
