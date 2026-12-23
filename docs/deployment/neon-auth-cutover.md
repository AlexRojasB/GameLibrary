# QA move from Supabase to Neon Auth and Object Storage

Spec: [038](../../specs/038-neon-auth-and-covers/spec.md). **Not executed. Each step needs
the owner's approval.** Do not merge `dev` into `qa` before steps 1–3: the build and the API
stop when their new settings are missing.

1. **Back up.** Create a Neon snapshot of the QA branch. Record each library's `id` and
   `user_id`, and each `cover_uploads` row's `id` and `storage_namespace`. Download the photos
   from Supabase Storage and record their SHA-256.
2. **Prepare Neon QA.** Enable Neon Auth, add `https://game-library-qa-web.vercel.app` as a
   trusted domain and turn on "revoke sessions on password reset". Create the private bucket
   `game-covers` and a credential with `storage:read` and `storage:write` only.
3. **Add settings.** Set the Railway values listed in the spec without redeploying. The QA
   workflow already passes the Vercel value. Keep the old Supabase values, and record the
   replaced `CoverUploads__StorageBaseUrl`, so rollback stays possible.
4. **Release.** Merge `dev` into `qa`. The workflow deploys both services and checks that
   `/api/auth/get-session` answers `null` without a session.
5. **Create the account.** The owner registers in the app, then sign-up is closed in Neon.
   Opening the app may create an empty library for the new account.
6. **Copy photos** to the new bucket under the same object keys and compare SHA-256.
7. **Relink, in one transaction.** Remove the new account's library only if it is empty. Set
   the old library's `user_id` to the new account id, and update the copied photos'
   `storage_namespace` to `<storage address>/game-covers`. Check row counts before committing.
8. **Verify.** Games, history, photo, a new upload, log out, reopening the installed app and a
   password reset email.
9. **Free the Supabase project.** Only after the owner confirms step 8.

## Rollback

Before step 9: restore the recorded `user_id` and `storage_namespace` values, point the Vercel
alias to the previous deployment and redeploy the previous Railway deployment. Photos uploaded
after step 4 exist only in Neon and must be copied back first.
