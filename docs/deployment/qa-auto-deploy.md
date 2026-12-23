# QA auto-deploy from the `qa` branch

Flow: `feature/*` → PR to `dev` → PR `dev` → `qa` → merge deploys QA automatically.
`main` stays reserved for production promotion.

`.github/workflows/deploy-qa.yml` runs on every push to `qa` and deploys **that exact
commit** to the existing QA services only:

1. **ci**: the full `ci.yml` (backend, postgres, frontend, e2e, native-runtime). If it
   fails, nothing is deployed.
2. **plan**: diffs against the previous `qa` commit. If new EF migrations are present,
   the run stops. Apply them to the QA Neon database manually, with owner approval,
   then run the workflow manually with `migrations_applied=true`. Backend deploys only
   when `src/backend/`, `deploy/qa/` or `tools/cover-native/` changed (or `force_backend`).
3. **backend**: `railway up` to the existing QA service (`a71ae868-…`), using the
   service's own settings (Dockerfile path, variables, sealed secrets). Then it waits
   for `/health/ready`, which also checks the database.
4. **frontend**: `vercel deploy --prod --skip-domain` to the existing QA project, then
   promotes only the `game-library-qa-web.vercel.app` alias. It checks the served bundle
   (QA API origin, no Supabase client, `/api/auth` answers, cache headers) and rolls the alias
   back automatically if a check fails.

Not automated: Neon migrations and grants, Neon Auth and Storage settings, Railway/Vercel
variables, Steam flags. No production resource is referenced.

## One-time owner setup

- Repository secrets (Settings → Secrets and variables → Actions):
  - `VERCEL_TOKEN`: a Vercel token with access to the QA team/project.
  - `RAILWAY_TOKEN`: a **project token** for the QA Railway project/environment.
- Optional: a GitHub environment named `qa` with a required reviewer, so each deploy
  waits for one click. Both deploy jobs already reference `environment: qa`.
- Create the `qa` branch at the commit currently deployed in QA (done: `5e06c25`).

## Rollback

Frontend: `vercel alias set <previous dpl_…> game-library-qa-web.vercel.app`.
Backend: redeploy the previous Railway deployment from the dashboard. Never roll back
the database with EF Down.
