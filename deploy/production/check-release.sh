#!/usr/bin/env bash
# Stops a production release before anything is deployed. Reads only public values.
set -euo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
fail() { echo "::error::$1"; exit 1; }

package=$(sed -nE 's/^  "version": "([^"]+)",?$/\1/p' "$root/src/frontend/package.json")
[[ "${VERSION:-}" == "$package" ]] || fail "Version '${VERSION:-}' does not match package.json ($package)."
[[ "${MIGRATIONS_APPLIED:-}" == true ]] || fail "Back up the production database, apply its migrations, then confirm it."

qa_targets=$(sed -nE 's/^  [A-Z_]+: (.+)$/\1/p' "$root/.github/workflows/deploy-qa.yml")
for name in API_URL WEB_DOMAIN NEON_AUTH_URL RAILWAY_SERVICE_ID VERCEL_ORG_ID VERCEL_PROJECT_ID; do
  value=${!name:-}
  [[ -n "$value" ]] || fail "Variable $name is missing in the GitHub environment 'production'."
  # A production release must never reach the QA services.
  # VERCEL_ORG_ID is the account and may be shared with QA.
  if [[ "$name" != VERCEL_ORG_ID ]] && grep -qxF -- "${value%/}" <<< "$qa_targets"; then
    fail "Variable $name points to QA."
  fi
done
[[ "$API_URL" =~ ^https://[a-z0-9.-]+$ ]] || fail "API_URL must be an HTTPS origin without a path."
[[ "$NEON_AUTH_URL" =~ ^https://[a-z0-9.-]+/[A-Za-z0-9/_-]+$ ]] || fail "NEON_AUTH_URL must be the HTTPS Auth URL of the Neon branch."
[[ "$WEB_DOMAIN" =~ ^[a-z0-9.-]+$ ]] || fail "WEB_DOMAIN must be a host name without https://."
echo "Version $package is ready to deploy to $WEB_DOMAIN."
