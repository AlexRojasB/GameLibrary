# Steam v2 — QA backup and rejection-only rollback preparation

Target: `1433cc5990b52839c28856061365b33b38d16419`. Local preparation only.
**No hosted backup, restore, migration, grant, service pause, deployment or activation
is authorized or executed by this document.** Existing merge CI 45502013532 is
5/5 PASS and was not rerun. Cover findings are not reopened or declared resolved.

## Owner waiver — this QA rollout only

The owner explicitly accepts possible loss of **all current QA data** and waives
the full real-QA backup and isolated restoration gate for this rollout only.
This is a risk acceptance, **not a successful backup/restore**, and does not
authorize deleting/resetting QA or modifying any hosted resource. The earlier real
backup attempt stopped before SQL connection; no real QA backup exists. Private
bindings remain dormant; the synthetic rehearsal is still synthetic-only evidence.

The historical backup procedure below is retained for future use, not executed or
required under this one-rollout waiver. Preservation checks, user isolation, global
legacy retirement/drain/reconciliation and separate mutation/deployment approvals
remain required. No migration, grant, cancellation, deployment or activation is
authorized by the waiver. Normal v2 remains `BuildReady=false` and runtime linking off.

Next approval: [rollback image publication readiness](steam-v2-qa-rollback-publication-readiness.md).

## Backup choice and costs

Use PostgreSQL 18 `pg_dump -Fc` over the existing direct Neon primary connection,
streamed into **OpenSSL CMS AES-256-GCM** encryption to an owner-controlled public
recipient certificate. Restore into **local, network-isolated PostgreSQL 18**, not
the source branch. No new Neon project/branch, paid resource or plan upgrade is needed.

The current Free plan permits logical exports. The previously inspected database
was PostgreSQL 18.7, approximately 31 MiB logical size, with six hours of history.
Current [pricing](https://neon.com/pricing) and
[backup documentation](https://neon.com/docs/guides/backup-restore) allow one manual
snapshot on Free **but bill snapshot storage at $0.09/GB-month**; a snapshot-count
allowance is not a free-storage guarantee. Scheduled snapshots require a paid plan.
Therefore do not create snapshots or enable schedules for this preparation.

Selected route: no additional Neon charge while within existing Free compute/egress
quotas (100 CU-hours/project and 5 GB/project egress). Export consumes existing
quota and may wake compute. Exhausted quotas require stopping, not upgrading.
Local Docker compute/disk and existing encrypted storage are the only other resources;
no new cloud storage subscription is assumed. Recheck plan/quota before execution.

Reserve at least **2 GiB free encrypted local disk** for this small QA database,
including PostgreSQL image/cache, restored files/WAL and temporary archive. Recompute
for growth: encrypted archive + authenticated plaintext archive + restored database
and WAL + images, with safety margin. Never assume compression ratio. Keep two
encrypted copies on separately controlled existing storage, per owner retention
policy; plaintext and private keys must not accompany shared artifacts.

The working volume must be encrypted and private (directory 0700, files 0600).
FileVault was observed on locally; the operator must verify the actual chosen
volume and Docker disk location, not assume external disks/cloud folders inherit it.
Decryption must authenticate successfully **before** pg_restore starts: directly
piping GCM plaintext into a restore can mutate the target before tag verification.

Permissions: reuse `neondb_owner` for read-only export without creating a new hosted
role/grant. `pg_dump` needs CONNECT, schema USAGE, SELECT on application tables and
ACCESS SHARE locks; inspected runtime lacks EF-history SELECT and is unsuitable.
Dump only `public` (all inspected application tables and EF history). Exclude ACLs,
owners, subscriptions and tablespaces; restore ownership and the separately reviewed
runtime privilege matrix explicitly. No globals/password dump, Auth or Storage backup.
This is an application-database recovery package, not a whole-provider backup.

Pinned PostgreSQL client/server image:
`postgres@sha256:c699303802144847d238196173655dbbecf7a96aeca1565f2b02eb671a1f0b6b`.
The exact local rehearsal, artifact receipts and logs are retained in ignored
`tmp/steam-v2-safe-rollback-1433cc5/`; do not commit images, keys or private logs.

## Artifact identity

The unchanged approved QA Dockerfile was built from a frozen `git archive` of the
target, not from a dirty checkout. Target tree:
`fe6ebf808d7c0c6451711b6047f1e5366eca317f`.

- Platform: Noble/glibc `linux/amd64`, pinned .NET 10 bases; non-root original entrypoint.
- Local image identity/digest:
  `sha256:9dd3b896800458a60ac3974ef5256538afa132650353bca43b98b136bc8402ee`.
- Saved artifact: `tmp/steam-v2-safe-rollback-1433cc5/rejection-1433cc5.docker.tar`.
- Archive SHA-256:
  `d061090e44c13abbbfd997daa45fb5496d9b90e7e537740e66391d581ca916b1`.
- Archive size: 106,473,472 bytes. Full OCI/Docker-save receipt: `artifact-receipt.json`.

This is a local immutable package, **not a registry publication or hosted deployment**.
Do not deploy an old legacy image merely because Railway labels it rollback-capable.
Do not substitute `railway up` source rebuilding for transfer of this tested digest.

### Executed local verification: PASS, 74 checks

The **exact saved image** ran as ordinary Production, with every built-in E2E switch
off and SecureLinkingEnabled=false, against PostgreSQL **18.7** before and after
the additive migration. It used the inspected restricted runtime grants plus only
UPDATE(cancelled_at) after migration, real ES256 JWT validation from synthetic HTTPS
OIDC/JWKS, TLS 1.3/VerifyFull to local PostgreSQL, and a synthetic HTTPS Steam-owned-
games endpoint. No DI readiness replacement, fake-auth mode or BuildReady edit.
The local network was internal, without published ports or external provider access.

Verified on both schemas: three unconditional legacy 410s/no proof cookie; all four
owner v2 operations 503 and callback failure redirect; no linking/provider effects;
existing account/import availability; catalog create/read/edit/delete; two-owner
isolation; explicit preview/import, duplicate suppression and metadata/manual-cover
preservation; no automatic Play Log; unlink preserving catalog/imports and legacy
receipts. Migrated-schema unlink cancelled only the outstanding v2 row and preserved
the consumed v2 receipt. Both exact-image processes exited cleanly, without OOM,
at the existing 500,000,000-byte/0.5-CPU cap. This is **not** G06/native load certification.

The synthetic backup rehearsal passed AES-256-GCM/RSA-3072 export/decryption,
tamper rejection before restore, full isolated restore with equality of all 12
table/EF-history fingerprints, and restored-role read/privilege checks. Synthetic
ciphertext was 33,030 bytes; that is not an estimate of the real QA backup size.
Private receipts: `artifact-smoke-results.json`, `backup-rehearsal-results.json`.

Setup-only corrections (not application defects) were preserved: Docker internal-
network port publication was replaced with an in-network driver; a generated
platform column was removed from seed INSERT; the newly empty restore target's
public-schema collision was handled explicitly. The server restart removed temporary
sources but the built image survived; it was recovered by digest, not rebuilt.
No successful CI job, cover investigation or complete E2E suite was rerun.

## Commands for the approved future backup window — NOT EXECUTED

Operator bindings, supplied privately before approval:
- `PG_SERVICE_DIR`: private 0700 directory with `pg_service.conf` and 0600 `pgpass`.
  Service `GAMELIBRARY_QA_PRIMARY_BACKUP`: direct host
  `ep-wispy-cherry-beqkq4cc.c-9.us-east-2.aws.neon.tech`, port 5432, database
  `neondb`, user `neondb_owner`, sslmode `verify-full`,
  sslrootcert `/etc/ssl/certs/ca-certificates.crt`,
  ssl_min_protocol_version `TLSv1.3`, connect_timeout 15. No pooled host.
- `RECIPIENT_CERT`: owner-approved RSA-3072-or-stronger public encryption certificate.
  Owner generates/holds the encrypted private key offline, separately from backups.
  Do not put a passphrase, key, password or connection URI in arguments/chat/Git.
- `BACKUP_DIR`, `RESTORE_WORK`: private directories on approved encrypted storage;
  `BACKUP_NAME`: unique release/window label. Never overwrite an earlier backup.

Public-key preparation is local and optional if an approved certificate exists:

```sh
umask 077
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -aes-256-cbc \
  -out "$OFFLINE_KEY_DIR/qa-backup-recipient.key.pem"
openssl req -new -x509 -sha256 -days 365 \
  -key "$OFFLINE_KEY_DIR/qa-backup-recipient.key.pem" \
  -subj '/CN=GameLibrary QA backup recipient' -out "$RECIPIENT_CERT"
```

These commands prompt the owner for the private-key passphrase; never use `-pass`
with a literal secret or store that secret with the backup. Record/independently
verify the public certificate fingerprint and its expiry before export.

After global legacy stop/drain/reconciliation and a refreshed preservation receipt,
the exact **source read-only** export/encryption command is:

```bash
set -euo pipefail
umask 077
PG_IMAGE='postgres@sha256:c699303802144847d238196173655dbbecf7a96aeca1565f2b02eb671a1f0b6b'
test ! -e "$BACKUP_DIR/$BACKUP_NAME.dump.cms"
test ! -e "$BACKUP_DIR/$BACKUP_NAME.dump.cms.partial"
docker run --rm \
  --mount "type=bind,source=$PG_SERVICE_DIR,target=/run/pg,readonly" \
  -e PGSERVICEFILE=/run/pg/pg_service.conf -e PGPASSFILE=/run/pg/pgpass \
  -e 'PGOPTIONS=-c default_transaction_read_only=on' \
  "$PG_IMAGE" pg_dump --dbname='service=GAMELIBRARY_QA_PRIMARY_BACKUP' \
  --format=custom --schema=public --no-owner --no-acl --no-tablespaces \
  --no-subscriptions --compress=gzip:6 --lock-wait-timeout=5s \
  2>"$BACKUP_DIR/$BACKUP_NAME.dump-errors.private" \
| openssl cms -encrypt -aes-256-gcm -binary -stream -outform DER \
  -out "$BACKUP_DIR/$BACKUP_NAME.dump.cms.partial" "$RECIPIENT_CERT"
mv "$BACKUP_DIR/$BACKUP_NAME.dump.cms.partial" "$BACKUP_DIR/$BACKUP_NAME.dump.cms"
shasum -a 256 "$BACKUP_DIR/$BACKUP_NAME.dump.cms" \
  > "$BACKUP_DIR/$BACKUP_NAME.ciphertext.sha256"
```

Before running it, the operator must verify the named service's host/project/branch,
database, role, TLS validation and primary status privately. Do not infer the target
from the database name alone. `pipefail` prevents a failed pg_dump being accepted as
an encrypted empty backup. Keep partial files failed/private, never label them usable.
Do not use `--verbose`, publish stderr or inspect plaintext contents in chat.
Record pg_dump/OpenSSL versions, size/hash, source identity, UTC window, EF-history
IDs, ACL receipt and aggregate preservation fingerprints in a private manifest.

### Authenticated decryption and isolated restoration

**This creates only a local disposable target, after separate approval to export
QA data to that encrypted machine.** No port is published and no network is attached.
The source connection directory is never mounted into the restore container.

```bash
set -euo pipefail
umask 077
shasum -a 256 -c "$BACKUP_DIR/$BACKUP_NAME.ciphertext.sha256"
test ! -e "$RESTORE_WORK/database.dump.partial"
test ! -e "$RESTORE_WORK/database.dump"
openssl cms -decrypt -inform DER -binary \
  -in "$BACKUP_DIR/$BACKUP_NAME.dump.cms" -recip "$RECIPIENT_CERT" \
  -inkey "$OFFLINE_KEY_DIR/qa-backup-recipient.key.pem" \
  -out "$RESTORE_WORK/database.dump.partial"
mv "$RESTORE_WORK/database.dump.partial" "$RESTORE_WORK/database.dump"
docker run --name gl-qa-restore-1433cc5 --network none \
  --label gamelibrary.task=qa-restore-1433cc5 \
  -e POSTGRES_HOST_AUTH_METHOD=trust -d "$PG_IMAGE"
```

Wait at most 45 seconds for `docker exec gl-qa-restore-1433cc5 pg_isready -h
127.0.0.1 -U postgres` to succeed; stop on failed startup rather than continue blindly.
Trust authentication is **local isolated-target only**, never a hosted configuration.

```sh
docker exec gl-qa-restore-1433cc5 psql -X -U postgres -d postgres \
  -v ON_ERROR_STOP=1 -c 'CREATE ROLE neondb_owner LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE;'
docker exec gl-qa-restore-1433cc5 createdb -U postgres \
  -O neondb_owner qa_restore_1433cc5
docker exec gl-qa-restore-1433cc5 psql -X -U neondb_owner \
  -d qa_restore_1433cc5 -v ON_ERROR_STOP=1 \
  -c "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public'"
```

Require the last count to be **zero**. Only this newly created, task-owned, empty
isolated target may have its empty public schema removed: custom-format archives
include `CREATE SCHEMA public`, so leaving the template's existing schema conflicts
with fail-closed single-transaction restoration. **Never execute this on Neon.**

```sh
docker exec gl-qa-restore-1433cc5 psql -X -U neondb_owner \
  -d qa_restore_1433cc5 -v ON_ERROR_STOP=1 -c 'DROP SCHEMA public;'
docker exec -i gl-qa-restore-1433cc5 pg_restore -U neondb_owner \
  -d qa_restore_1433cc5 --no-owner --no-acl --no-tablespaces \
  --exit-on-error --single-transaction < "$RESTORE_WORK/database.dump"
```

Verification: compare all application-table counts and canonical row fingerprints
including Libraries, Steam accounts, imports, manual metadata, Play Log, covers,
legacy receipts and EF history against the **paused export baseline**, not a dated
snapshot. Compare column/check/index/FK definitions and validation states. Recreate
the inspected least-privilege runtime role/ACLs locally (no original password); test
SELECT and denials of DDL, history reads and account-identity UPDATE. Require no
orphans/duplicate links and no unexplained hash change; record duration/RPO/RTO
observations, not invented guarantees. Listing an archive is not a restore test.

Retain ciphertext plus public manifest/ACL recovery instructions on both approved
storage locations. After successful verification, remove task-owned plaintext and
the local restore container/volume under explicit cleanup scope. File deletion is
not guaranteed secure erasure on APFS/snapshots; encrypted storage is mandatory.
Never point the QA API at this restored copy or replace/finalize the Neon primary
as part of this rehearsal. Actual disaster data recovery needs a separate decision.

## Consolidated execution checklist — approvals remain pending

### A. Completed preparation

- [x] Reuse successful merge CI; freeze source SHA/tree and package the rejection-only image.
- [x] Save immutable image/archive identity; verify archive hash and all 15 content-addressed blobs.
- [x] Verify the exact image on old/migrated schemas, with restricted grants and normal JWT security.
- [x] Rehearse encrypted export, authenticated decryption, tamper rejection and complete isolated restore using synthetic data.
- [x] Prepare the sole additive EF script and minimum unlink grant under `deploy/qa/review/`.
- [x] Keep legacy rejected and normal v2 hard-disabled; no application code/dependency change.

These close local **method/package preparation**, not actual QA backup, global
retirement, hosted compatibility, operational privacy or activation acceptance.
The final review SQL files were also executed successfully only on a fresh,
network-none disposable PostgreSQL 18 target: preservation before/after migration,
the unchanged generated migration, guarded unlink grant and schema/grant postchecks.
Receipt: `tmp/steam-v2-safe-rollback-1433cc5/review-sql-validation.json`.

### B. Permission and pre-window prerequisites

- [ ] Name owner/operator/reviewer, maintenance window, exact resources and recovery deadline.
- WAIVED for this rollout only: real QA export, recipient/key custody, two-copy
  backup retention and isolated restoration gate. Not verified/passed; no deletion authorized.
- [ ] Recheck current source/EF history/grants, plan and remaining compute/egress quota.
  Existing observation: only missing migration is `20261124041656_AddSteamSecureLinkTransactions`.
- [ ] Approve artifact delivery. Railway requires a pullable registry image for an
  image-source deployment; **the local `game-library-qa-api@sha256:...` name is not
  a pullable hosted registry URL**. Owner must name an approved registry/visibility,
  access mechanism and any storage/egress cost before publication. No registry was
  created, credentials requested, package pushed or image made public here. Private
  registry credentials, if needed, stay in the provider secret UI. Do not claim
  registry publication is free without its selected plan/cost receipt.
- [ ] Publish only after that separate authorization, obtain the registry manifest
  digest and verify config/layer identity against the local artifact. If a registry
  rewrites the manifest, retain both manifest digests and prove identical config/
  layers; do not silently certify a different binary. Bind the final immutable URI
  before accepting any deployment. This is an execution binding, not a reason to rebuild source.
- [ ] For a coordinated frontend update, separately bind frontend `1433cc5` output
  digest and approved QA public build config; no frontend package/deployment is
  claimed in this backend rollback preparation. Keep old tabs/aliases in the inventory.

Local image recovery/transfer verification (no hosting side effect):

```sh
printf '%s  %s\n' \
  d061090e44c13abbbfd997daa45fb5496d9b90e7e537740e66391d581ca916b1 \
  tmp/steam-v2-safe-rollback-1433cc5/rejection-1433cc5.docker.tar | shasum -a 256 -c -
docker image load -i tmp/steam-v2-safe-rollback-1433cc5/rejection-1433cc5.docker.tar
docker image inspect sha256:9dd3b896800458a60ac3974ef5256538afa132650353bca43b98b136bc8402ee
```

### C. Global legacy retirement and final recovery point

- [ ] Approve **whole-QA-API downtime**, not a fictitious linking-only maintenance
  promise for the old binary. Preserve the owner's Library/link/imports.
- [ ] Inventory every serving/direct/alias route, replica, old revision, restart,
  scale-out, automation and rollback source; prohibit revival of legacy builds.
  Previously observed current Railway deployment:
  `71864044-331f-4fb1-90a3-48462f739aac`. Recheck immediately before the command:

```sh
railway down --project 98f96e6c-071e-4732-a067-26523989607f \
  --environment 0bd20cd5-1cd4-437c-9e66-8881f7983804 \
  --service a71ae868-726b-4f7a-8910-09c1887140c1 --yes
```

- [ ] Require the current deployment to match the reviewed ID or stop for review.
  The command removes that service's latest deployment, **not** its database or
  project, and is not authorized now. Confirm no old process can restart/grant.
- [ ] Drain already admitted callbacks/provider/SQL work and reconcile uncertain
  COMMIT outcomes on the primary after writers/locks resolve. No fixed wait, flag,
  disconnect, quiet log or process counter zero proves global quiescence.
- [ ] While paused, refresh the private preservation baseline with the attached
  read-only SQL. Compare preservation/schema/ACL receipts after separately approved
  changes. The real backup/restore/two-copy gate is waived for this rollout only,
  not marked passed; there is no verified real-QA recovery point.
- [ ] Missing real backup no longer blocks this rollout under the owner's explicit
  waiver. Migration/deployment still require separate approval and all other gates;
  never recover availability by reviving a legacy writer or resetting QA.

### D. Sole migration and minimum unlink grant

Approved target must remain Neon `super-fire-30188358` / branch
`br-muddy-base-be5m73fj` / direct primary `ep-wispy-cherry-beqkq4cc` / `neondb`.
`GAMELIBRARY_QA_PRIMARY_MIGRATOR` must be privately bound to that primary with
`neondb_owner`, VerifyFull/TLS 1.3 and approved CA/passfile. The named service is
an operator prerequisite, not a secret installed by this task. Never infer project
identity from `current_database()` alone.

```sh
REVIEW_DIR="$(pwd)/deploy/qa/review"
qa_psql() {
  docker run --rm -i \
    --mount "type=bind,source=$PG_SERVICE_DIR,target=/run/pg,readonly" \
    --mount "type=bind,source=$REVIEW_DIR,target=/review,readonly" \
    -e PGSERVICEFILE=/run/pg/pg_service.conf -e PGPASSFILE=/run/pg/pgpass \
    "$PG_IMAGE" psql 'service=GAMELIBRARY_QA_PRIMARY_MIGRATOR' \
    -X -v ON_ERROR_STOP=1 -v VERBOSITY=terse "$@"
}
qa_psql -f /review/steam-v2-1433cc5-preservation.sql
qa_psql \
  -c "SET search_path=public; SET lock_timeout='5s'; SET statement_timeout='30s'; SET transaction_timeout='60s'" \
  -f /review/steam-v2-1433cc5-migration.sql
qa_psql -f /review/steam-v2-1433cc5-unlink-grant.sql
qa_psql -f /review/steam-v2-1433cc5-postchecks.sql \
  -f /review/steam-v2-1433cc5-preservation.sql
```

Commands above require separate hosted DDL/grant permission and an approved
PostgreSQL 18 client execution location. `psql` is not installed on the host; the
pinned client image can run them with the same private service/passfile mount and
the review directory read-only, as in the backup command. Never substitute a pooler.
Keep output/errors private. The exact EF-generated migration SHA-256 is
`f9a02ed039a988eb275a1af7b2a946861f066fc380e1bcaf5fcee0cc7b315122`.
It is a review export of the authoritative EF migration, not a second schema flow.

- [ ] Verify seven columns/types, five validated v2 checks, valid expiry/live-Library
  indexes and unchanged existing unique/FK definitions. Expect EF history 11→12
  (its fingerprint intentionally changes); all existing catalog/account/original
  legacy-field fingerprints must remain unchanged.
- [ ] Existing legacy rows remain version 1; no fabricated verifier or staged ID.
- [ ] Approve **only UPDATE(cancelled_at)** for `game_library_qa_runtime` here.
  Existing SELECT/INSERT and UPDATE(consumed_at) suffice for other disabled paths;
  no new DELETE, broad UPDATE, immutable-column/account-identity UPDATE, DDL, history
  access, role/password reset, PUBLIC or default-ACL change is needed.
- [ ] Confirm no outstanding v2 rows. If unexpected writers/nonzero rows appear,
  stop: any cancellation requires the separate runbook barrier and bounded operator
  permission (one Library/at most 100 rows, 5s/10s/15s), never a global UPDATE.
- [ ] Unknown COMMIT: reconcile real history/schema/writer outcome before retrying.
  Do not execute Down, compensate by deleting accounts, or mark legacy rows consumed.

### E. Disabled QA deployment and safe operational rollback

- [ ] Approve only the named existing Railway QA service/environment and final
  immutable registry URI, plus any coordinated frontend artifact. No new service,
  registry subscription, changed resource budget or automatic Git deployment.
- [ ] Set `SteamIntegration__SecureLinkingEnabled=false` without redeploying the
  old image; preserve independent approved preview/import configuration, exact
  origins/JWT trust, uploads off and cleanup opt-out. Attest all E2E flags false.
  `BuildReady=false` remains unchanged in the packaged binary.

Exact proposed service configuration operation (review only, not called):

```text
railway.set-variables({projectId:"98f96e6c-071e-4732-a067-26523989607f",
 environmentId:"0bd20cd5-1cd4-437c-9e66-8881f7983804",
 serviceId:"a71ae868-726b-4f7a-8910-09c1887140c1", skipDeploys:true,
 variables:{"SteamIntegration__SecureLinkingEnabled":"false"}})

railway.connect-service-source({projectId:"98f96e6c-071e-4732-a067-26523989607f",
 environmentId:"0bd20cd5-1cd4-437c-9e66-8881f7983804",
 serviceId:"a71ae868-726b-4f7a-8910-09c1887140c1", staged:true,
 image:"<owner-approved pullable registry URI pinned by verified digest>"})
```

The image placeholder is deliberately **not executable** until publication/access
and cost are approved and a real URI is bound. Review the staged source/config
diff before a separate explicit deployment acceptance. The direct tool only accepts
public images; private image access requires the owner's provider UI configuration,
not exposing registry credentials in tool calls. Do not silently make code public.

- [ ] Verify every actual serving image/config/replica, legacy 410 routes and v2
  unavailability, normal authentication, catalog/status and approved two-tester
  import/unlink smoke; never mutate the owner's account as a test.
- [ ] Check all preservation receipts and effective grants. Keep rollback anchor
  available by immutable digest; no startup migration/predeploy migration command.
- [ ] For a later eligible release rollback: pause all v2 admission, drain/reconcile,
  finish approved bounded invalidation if needed, then deploy this verified disabled
  image with the gate off. Preserve additive schema, accounts, receipts and imports.
  Do not restore an old database snapshot merely to perform a code rollback.
- [ ] If the rejection-only image itself cannot run safely, stay paused and request
  roll-forward or wider maintenance; it is not an independent fallback for every
  regression in this same candidate. No old insecure binary is an alternative.

**Still separate:** artifact publication/access, maintenance/global retirement,
hosted migration/grant/deployment and smoke approval. Actual QA backup/restore is
waived for this rollout only, not verified or executed.
Real Steam/browser/installed-PWA/privacy gates and any eligibility/activation change
remain outside this task. Stop for authorization; no operational checkbox is closed
solely by local tests.
