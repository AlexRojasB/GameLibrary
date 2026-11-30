# QA rejection-only rollback image — publication readiness

**Preparation only. No publication, resource creation, cost, Railway configuration,
deployment, migration, transaction invalidation or Steam v2 activation authorized
or performed. CI and completed functional validation were not rerun.**

## Decision and remaining approvals

Private GHCR is technically suitable for the verified OCI image, **conditional on
Railway Pro and owner-controlled package credentials**. Do not upgrade any plan.
The current Railway workspace subscription could not be freshly verified; CLI
identity metadata returned its ID but no plan. Historical Hobby evidence is not
a current plan attestation. The owner must verify the target workspace's Billing
page before choosing this route.

Approve separately:

1. Registry/namespace/package: `ghcr.io/alexrojasb/game-library-qa-rollback`.
   Package-name availability/existing visibility remains **unverified** (403).
2. Visibility: **private** (recommended if existing Pro is confirmed), or the
   explicitly public alternative below. A public source repository is not consent
   to publish an image publicly.
3. Costs: GHCR container storage/bandwidth currently $0; no Railway upgrade unless
   separately approved. Publication approval does not approve Railway configuration
   or deployment. Stop if eligibility, permissions, visibility or pricing differs.

The owner waived real-QA backup/restoration for this rollout only, accepting loss
of all current QA data. No real backup exists; the waiver is not permission to
delete/reset QA and does not remove any other operational/security gate.

## Exact artifact and proposed immutable URI

| Identity | Value |
| --- | --- |
| Source commit | `1433cc5990b52839c28856061365b33b38d16419` |
| Source tree | `fe6ebf808d7c0c6451711b6047f1e5366eca317f` |
| Local OCI index / Docker image ID | `sha256:9dd3b896800458a60ac3974ef5256538afa132650353bca43b98b136bc8402ee` |
| Local linux/amd64 manifest | `sha256:6b8bfe63319de17c7c52f358438577adf783408114e06cfe22185122038ee643` |
| Runnable image config | `sha256:aa7b1d6581ff2911ad51a57a7d95c19637d8414e09320ef05629bad97e7ac60c` |
| Saved archive checksum | `d061090e44c13abbbfd997daa45fb5496d9b90e7e537740e66391d581ca916b1` |

Existing Docker inspection confirmed this revision label, local ID and
`linux/amd64`; no rebuild/relabel or functional validation was performed. Runtime:
Noble/glibc .NET 10, original non-root UID 1654. The index also contains the existing
unknown-platform attestation; do not rebuild or discard it to associate a repository.

Proposed publication tag (not an immutable deployment reference):

```text
ghcr.io/alexrojasb/game-library-qa-rollback:rejection-1433cc5990b52839c28856061365b33b38d16419
```

Proposed immutable deployment reference, deliberately incomplete until publication:

```text
ghcr.io/alexrojasb/game-library-qa-rollback@sha256:<GHCR_REGISTRY_MANIFEST_DIGEST>
```

**No registry digest exists yet.** The local `9dd3…` index, platform manifest,
config and tar checksum are different identities. GHCR may preserve the index
digest, but that must be observed, never assumed. Record the registry descriptor
digest and compare the runnable config and ordered compressed-layer digest/size
list with the saved artifact before binding the final URI. Different config/layer
bytes fail verification; do not silently rebuild or certify a substitute.

## Permissions, privacy, costs and limits

- GitHub repository `AlexRojasB/GameLibrary` is **PUBLIC**; current viewer is ADMIN.
  GHCR package permissions/visibility are separate. Current CLI authentication
  lacks `read:packages`/`write:packages`; package metadata returned **403**. Repository
  admin rights do not establish package availability or publishing permission.
- GHCR supports Docker schema-2 and OCI. First publication of a new package is
  private by default. A pre-existing public package is **not** made private by push;
  verify the exact target's existence/visibility before publication. Stop on conflict.
- Publisher: owner-managed **classic PAT**, `write:packages`, with appropriate
  namespace/package Write access. Railway: separate **classic PAT** with only
  `read:packages` and package Read access. Set expiry/rotation; no `delete:packages`
  or broad `repo` scope is needed for this personal-namespace proposal. Do not
  refresh scopes, request/print tokens or place them in Git, arguments or logs.
- Use the owner's existing secure Docker credential helper for local login.
  Do not fall back to plaintext/base64 `auth` storage. Railway's pull token belongs
  only in its Registry Credentials UI, not application environment variables.
- Keep this package's access granular. Do not add a repository-source label,
  auto-associate it with the public repository or enable repository permission
  inheritance as a shortcut. Association/access inheritance and visibility are
  distinct settings. No label change/rebuild is approved.
- Official GitHub billing docs say **Container registry image storage and bandwidth
  are currently free**, including private GHCR images. Generic Packages Free quotas
  (500 MB storage/1 GB transfer) and Pro quotas (2 GB/10 GB) are not the applicable
  billable allowance for the current container exemption. This is not a promise of
  unlimited service or permanent free pricing; GitHub account plan/quota headroom
  could not be established from the current authentication.
- Published GHCR limits: **10 GB per layer**, **10-minute upload timeout**. Existing
  compressed layers total **106,446,350 bytes**, largest **37,624,241 bytes**; saved
  archive is **106,473,472 bytes**. Layer size is comfortably below the limit;
  upload duration still depends on connectivity. No retries against an uncertain
  publication until registry state has been inspected.
- Railway private-registry credentials require **Pro**. Published Pro price:
  **$20/workspace/month including $20 usage**; Hobby: **$5/month including $5 usage**.
  If the workspace is still Hobby, the base-fee difference is $15/month, subject
  to billing/proration and actual resource usage. Existing service usage is not
  made free by registry choice. No upgrade or hosted compute is authorized here.

## Publication commands — REVIEW ONLY, after explicit approval

Preconditions: owner has approved package/private visibility/cost; verified an
unused package name or an existing private package with correct Write permission;
confirmed the Railway plan decision; and configured a secure Docker credential
helper. Authentication is interactive: enter the publisher PAT only at Docker's
password prompt. Do not use a normal GitHub password, shell tracing, token literals
or `gh auth token` output. These commands push the existing image, not a new build.

```bash
set -euo pipefail
umask 077
LOCAL_IMAGE='sha256:9dd3b896800458a60ac3974ef5256538afa132650353bca43b98b136bc8402ee'
PACKAGE='ghcr.io/alexrojasb/game-library-qa-rollback'
TAG="$PACKAGE:rejection-1433cc5990b52839c28856061365b33b38d16419"

# Record publication metadata privately, outside the repository.
# Owner supplies a NEW absolute directory on approved private storage.
: "${PUBLICATION_RECEIPTS:?Set a new private absolute receipt directory}"
case "$PUBLICATION_RECEIPTS" in /*) ;; *) exit 1 ;; esac
mkdir -m 700 "$PUBLICATION_RECEIPTS"

# Hosted write below: NOT approved/executed by this readiness task.
docker login ghcr.io --username AlexRojasB
docker image tag "$LOCAL_IMAGE" "$TAG"
docker image push "$TAG"

docker buildx imagetools inspect "$TAG" --format '{{json .Manifest}}' \
  > "$PUBLICATION_RECEIPTS/registry-descriptor.json"
REGISTRY_DIGEST="$(python3 - "$PUBLICATION_RECEIPTS/registry-descriptor.json" <<'PY'
import json, re, sys
d = json.load(open(sys.argv[1]))['digest']
assert re.fullmatch(r'sha256:[0-9a-f]{64}', d), 'Unexpected registry digest'
print(d)
PY
)"
IMMUTABLE="$PACKAGE@$REGISTRY_DIGEST"
docker buildx imagetools inspect "$IMMUTABLE" --raw \
  > "$PUBLICATION_RECEIPTS/registry-root.json"
AMD64_DIGEST="$(python3 - "$PUBLICATION_RECEIPTS/registry-root.json" <<'PY'
import json, re, sys
j = json.load(open(sys.argv[1]))
assert j.get('manifests'), 'Expected original OCI index; review changed envelope'
m = [x for x in j['manifests'] if x.get('platform', {}).get('os') == 'linux'
     and x.get('platform', {}).get('architecture') == 'amd64']
assert len(m) == 1, 'Unexpected runnable platform set'
assert re.fullmatch(r'sha256:[0-9a-f]{64}', m[0]['digest'])
print(m[0]['digest'])
PY
)"
docker buildx imagetools inspect "$PACKAGE@$AMD64_DIGEST" --raw \
  > "$PUBLICATION_RECEIPTS/registry-amd64.json"
python3 - "$PUBLICATION_RECEIPTS" <<'PY'
import json, pathlib, tarfile
r = pathlib.Path(__import__('sys').argv[1])
archive = pathlib.Path('tmp/steam-v2-safe-rollback-1433cc5/rejection-1433cc5.docker.tar')
with tarfile.open(archive) as t:
    def blob(d):
        return json.load(t.extractfile('blobs/sha256/' + d.split(':', 1)[1]))
    index = blob('sha256:9dd3b896800458a60ac3974ef5256538afa132650353bca43b98b136bc8402ee')
    local = blob('sha256:6b8bfe63319de17c7c52f358438577adf783408114e06cfe22185122038ee643')
remote_index = json.loads((r / 'registry-root.json').read_text())
remote = json.loads((r / 'registry-amd64.json').read_text())
assert remote['config']['digest'] == local['config']['digest'], 'Config mismatch: STOP'
assert [(x['digest'], x['size']) for x in remote['layers']] == [
    (x['digest'], x['size']) for x in local['layers']], 'Layer mismatch: STOP'
# Preserve existing attestation and platform descriptors; a rewrite needs review.
assert remote_index['manifests'] == index['manifests'], 'Index descriptors changed: STOP for review'
print('Published runnable config/layers and index descriptors match the saved artifact.')
PY
printf '%s\n' "$IMMUTABLE" > "$PUBLICATION_RECEIPTS/immutable-uri.txt"
```

After publication, verify package visibility/access in GitHub settings using
owner-authorized package access, record UTC times and push outcome alongside these
receipts, and stop on any mismatch. Do not retry a push blindly after an ambiguous
network failure. Do not change package visibility or grant repository access to
make a failed pull work. No functional test/CI rerun is part of this transfer check.

## Railway configuration — later, separately authorized

Exact existing target: workspace `6636d7dc-798b-4470-8376-b36089020713`, project
`98f96e6c-071e-4732-a067-26523989607f`, QA environment
`0bd20cd5-1cd4-437c-9e66-8881f7983804`, service
`a71ae868-726b-4f7a-8910-09c1887140c1`. Do not create another service.

1. Verify **Pro** in the correct workspace. If absent, stop for a cost/plan decision.
2. In the service **Settings → Source → Registry Credentials**, configure the
   separate GHCR classic PAT with `read:packages` and package Read access. GHCR uses
   the simplified token flow; provide the GitHub account name if the UI asks for
   username. Do not use the publisher Write token for runtime pulls.
3. Set image source to the **verified immutable URI**, not the tag, local name or
   source-rebuild workflow. The direct source tool does not accept private-registry
   credentials; use the provider UI for this boundary. Inspect pending changes and
   any automatic-deploy behavior before saving; no setting is changed in this task.
4. Only under subsequent rollout authorization: preserve current resource caps and
   secrets; keep `SteamIntegration__SecureLinkingEnabled=false`, all E2E flags off,
   uploads/cleanup disabled as required, `BuildReady=false` unchanged, and no
   startup/predeploy migration. Follow retirement/drain/reconciliation and reviewed
   additive-migration/grant gates independently. Do not deploy or activate now.

Private pulls are documented as supported; an actual authenticated Railway pull
has **not** been tested because that would require unauthorized configuration/
deployment. Registry credentials need future maintenance and rotation.

## One alternative: explicitly public GHCR

If private pulls are unsuitable because Pro is unavailable and no upgrade is
approved, use the **same GHCR package with explicitly approved public visibility**.
GHCR public pulls are anonymous, so Railway private credentials/Pro are not needed
for registry access. Container storage/bandwidth remain currently $0; existing
Railway service usage still applies. Do not upgrade a plan.

First push remains private; after separately approved visibility review the owner
would change it to public in GitHub package settings. **Once public, GitHub does
not allow changing the package back to private.** Anyone may download/retain the
image, layers, embedded source metadata and attestations. Public source does not
prove every artifact byte is safe for public distribution: this alternative needs
an explicit artifact-disclosure review before changing visibility. No public
visibility change or anonymous-pull test was performed. Keep private by default.

## Official references

- [GHCR formats, authentication, default privacy and limits](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-container-registry)
- [GitHub Packages billing and container exemption](https://docs.github.com/en/billing/managing-billing-for-your-products/managing-billing-for-github-packages/about-billing-for-github-packages)
- [Package access, inheritance and irreversible public visibility](https://docs.github.com/en/packages/learn-github-packages/configuring-a-packages-access-control-and-visibility)
- [Railway private registries and Pro requirement](https://docs.railway.com/builds/private-registries)
- [Railway pricing](https://railway.com/pricing)
- [Docker registry manifest inspection](https://docs.docker.com/reference/cli/docker/buildx/imagetools/inspect/)
