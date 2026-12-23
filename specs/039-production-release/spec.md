# 039 — Production release 1.0 (GL-05, GL-24)

Status: **Code prepared, nothing deployed** (2026-12-23). Creating production services,
publishing and enabling Steam linking in production each need separate owner approval.
No schema change or EF migration. QA behavior and its workflow do not change.

The owner decided that 1.0 is for personal use only, with sign-up closed.

## Behavior

1. **Deployment.** `deploy-production.yml` runs only by hand and only from `main`. It checks
   the version, the migrations confirmation and the targets, runs the full CI, deploys the
   API, waits for it to be ready and then moves the web domain. A failed web check restores
   the previous web deployment. The API is rolled back by hand in Railway.
2. **Targets.** They live in the GitHub environment `production`, never in the repository.
   The run stops if one is missing or belongs to QA.
3. **Health.** `GET /health` still means "the process is up" and never touches the database.
   `GET /health/ready` is new, anonymous, and answers 200 when the database answers or 503
   after at most 10 seconds. It returns no details. Frequent monitors should use `/health`:
   calling `/health/ready` every few minutes would keep the Neon database awake.
4. **Memory.** The production image limits the .NET heap to 200 MiB and glibc to two memory
   pools, for a 512 MiB container.
5. **Logs.** The production image includes `appsettings.Production.json`, which silences the
   log line for every SQL command. The QA image excludes that file by mistake.
6. **Version.** The frontend package is 1.0.0.

## Memory evidence (GL-24)

Local containers, 0.5 CPU, 2026-12-23. Maximum load is 2 uploads, 8 cover reads and 3 library
requests at once for 35 seconds, with photos of 3.1 to 3.4 MB and simulated storage.

| Load | Limit | Heap and pool limits | Peak | Result |
| --- | --- | --- | --- | --- |
| One person (1 upload, 4 covers, 1 library) | 477 MiB | no | 220 MiB | passed |
| Maximum | 477 MiB | no | 375–477 MiB | killed for memory in 2 of 3 runs |
| Maximum | 512 MiB | no | 469 MiB | passed, 1 run |
| Maximum | 477 MiB | yes | 278 and 350 MiB | passed, 2 of 2 runs |

QA peaked at 253 MiB between 2026-11-18 and 2026-12-23. This is not a guarantee: repeat the
maximum load on Railway before release.

## GitHub environment `production`

| Kind | Name | Value |
| --- | --- | --- |
| Variable | `API_URL` | API origin, `https://` and no path |
| Variable | `WEB_DOMAIN` | web host name, without `https://` |
| Variable | `NEON_AUTH_URL` | Auth URL of the production Neon branch |
| Variable | `RAILWAY_SERVICE_ID`, `VERCEL_ORG_ID`, `VERCEL_PROJECT_ID` | production identifiers |
| Secret | `RAILWAY_TOKEN` | project token of the production Railway project |
| Secret | `VERCEL_TOKEN` | token with access to the production Vercel project |

In Railway, set the Dockerfile path to `deploy/production/Dockerfile` and the health check to
`/health/ready`. The API settings are the ones listed in spec 038, with production values.

## Out of scope

Creating services, copying the library, backups, alerts, Steam linking in production, and
any change to QA.
