# 038 — Login and covers on Neon

Status: **Implemented, not released** (2026-12-23). The owner approved preparing the code.
Changing QA, pausing Supabase and any production step need separate approval.
Supersedes the provider choices in specs 002, 013, 021 and 031. Their other rules stay.
No schema change or EF migration.

## Why

The free Supabase plan allows two active projects. Application data is already on Neon,
so moving login and cover storage there frees Game Library's Supabase project.

## Login

1. **Provider.** Neon Auth (managed Better Auth), one per Neon branch.
2. **Same origin.** The browser only calls `/api/auth/*` on the app's own domain. The Vercel
   function `src/frontend/api/auth.mjs` forwards seven allow-listed operations to Neon, so
   the HttpOnly session cookie is first-party. Script cannot read that cookie.
3. **API token.** The app gets a 15-minute JWT from the session, keeps it in memory only,
   and renews it on demand. The API still receives `Authorization: Bearer <JWT>`.
4. **Validation.** The API accepts only EdDSA (Ed25519) signatures from the branch's JWKS,
   with issuer and audience equal to the Auth URL's origin. .NET has no Ed25519, so
   BouncyCastle verifies signatures. `sub` is still the only identity used for ownership.
5. **Startup.** Without a valid `Authentication:NeonAuthBaseUrl` the API does not start,
   so a deployment missing the setting fails instead of rejecting every user.
6. **Opening the app.** The account's id and email are cached on the device so the app opens
   at once and offline. The cache is not a credential and grants no API access.
7. **Keep me signed in.** Unchecked now means "until the browser closes", shared by its
   tabs. Before, it was one tab. Checked sessions last 7 days on Neon.
8. **Log out.** If the service cannot confirm it, the user stays signed in and sees an error,
   because the cookie would still be valid.
9. **Passwords.** Minimum 8 characters (was 6). Reset links carry a single-use `?token=`,
   removed from the address before the app starts. Resetting does not touch a session
   already open in that browser.

## Covers

1. Private Neon Object Storage bucket `game-covers`, reached only by the API through the S3
   protocol (path-style, Signature V4). No SDK was added.
2. Spec 013 is unchanged: server-generated keys, no overwrite (`If-None-Match: *`), private
   bucket check, API-only bytes, no signed URLs.
3. `cover_uploads.storage_namespace` includes the storage address, so existing photos must
   be copied and their namespace updated during the move.

## Settings

| Where | Name | Secret |
| --- | --- | --- |
| Vercel (build and runtime, set by `deploy-qa.yml`) | `NEON_AUTH_BASE_URL` | no |
| Railway | `Authentication__NeonAuthBaseUrl` | no |
| Railway | `CoverUploads__StorageBaseUrl`, `CoverUploads__StorageRegion` | no |
| Railway | `CoverUploads__StorageAccessKeyId`, `CoverUploads__StorageSecretAccessKey` | yes |

`Authentication__Schemes__Bearer__*` and `CoverUploads__StorageCredential` are no longer read.

## Moving QA

See the [runbook](../../docs/deployment/neon-auth-cutover.md). Accounts cannot be copied:
the user registers again and the existing library is linked to the new account.
