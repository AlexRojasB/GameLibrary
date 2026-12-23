# 039 — QA as the daily-use app (GL-05, GL-24)

Status: **Implemented, not released to QA** (2026-12-23). No schema change or EF migration.

The owner decided on 2026-12-23 not to create a separate production: the existing QA
deployment is the app for daily, personal use, with sign-up closed.

## Behavior

1. **Health.** `GET /health` still means "the process is up" and never touches the database.
   `GET /health/ready` is new, anonymous, and answers 200 when the database answers or 503
   after at most 10 seconds, without details. The QA workflow waits for it after a deploy.
   Frequent monitors should use `/health`, so they do not keep the Neon database awake.
2. **Memory.** The QA image limits the .NET heap to 200 MiB and glibc to two memory pools.
3. **Logs.** The QA image now includes `appsettings.Production.json`. It was excluded by
   mistake, so the API logged every SQL command.

## Memory evidence (GL-24)

Local containers, 0.5 CPU, 2026-12-23. Maximum load is 2 uploads, 8 cover reads and 3 library
requests at once for 35 seconds, with photos of 3.1 to 3.4 MB and simulated storage. The
Railway limit is 500,000,000 bytes (477 MiB).

| Load | Limit | Heap and pool limits | Peak | Result |
| --- | --- | --- | --- | --- |
| One person (1 upload, 4 covers, 1 library) | 477 MiB | no | 220 MiB | passed |
| Maximum | 477 MiB | no | 375–477 MiB | killed for memory in 2 of 3 runs |
| Maximum | 512 MiB | no | 469 MiB | passed, 1 run |
| Maximum | 477 MiB | yes | 278 and 350 MiB | passed, 2 of 2 runs |

QA peaked at 253 MiB between 2026-11-18 and 2026-12-23. This is not a guarantee.

## Out of scope

Backups, alerts, and any change to the live Railway, Vercel or Neon settings.
