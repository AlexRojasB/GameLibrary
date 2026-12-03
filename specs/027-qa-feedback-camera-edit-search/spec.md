# 027 - QA feedback: camera cover, Library Edit, Manage board game search

## Status

`Implemented` (requested directly by the owner after testing the QA build, 2026-12-02).

## 1. Bug: Take photo shows no editor and Save keeps no cover

Observed on the installed PWA: the photo is taken, but the cover editor (preview,
"Use image") never appears, so Save has no local cover to upload.

Cause: opening the camera (or the OS file picker) hides the page. When it becomes
visible again Supabase re-announces the stored session (`SIGNED_IN`) with a freshly
parsed object. `AuthService` replaced its session snapshot on every announcement,
and the cover selector re-ran its upload-options check on any snapshot change. That
check sets uploads to disabled until the request returns, and `chooseFile` silently
ignored a photo that arrived in that window.

Fix:

- `AuthService` keeps the current snapshot when an announced session is unchanged
  (same tokens, expiry and user). Real token refreshes still replace it.
- The cover selector ties the upload-options check to the account/session identity
  (`coverSessionKey`), not to the token snapshot, so a token refresh while the
  camera is open no longer disables uploads.
- A photo that cannot be used is never dropped silently; the selector shows an alert.

## 2. Library Edit opens the specific game in Manage, in edit mode

Library's Edit navigates to `/video-games` or `/board-games` with router navigation
state `{ editGameId }` (see `features/games/edit-request.ts`). After the list loads,
the page scrolls to that game, opens its edit dialog, and returns focus to its card
on close. Navigation state instead of a URL parameter keeps contextual Back
("Back to Library") working and means a reload never reopens the editor. If the game
no longer exists, the page says so and opens nothing.

## 3. Manage board game search

Manage Board games gets the same title search as Manage Video games (GL-15 / 019):
labelled search box, Clear search, server-side search through the owner-scoped
Library endpoint (`gameType=BoardGame`, `sort=NameAsc`), "found" count and a
distinct no-match state that keeps Add available.
