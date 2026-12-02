# 028 - Picker Edit opens the drawn game; single account display on Home

## Status

`Implemented` (backlog GL-11 and GL-23, approved by the owner 2026-12-02).

## 1. GL-11: Edit from the Random Picker opens the drawn game

The Picker result card's Edit button navigated to `/video-games` or `/board-games`
without saying which game to edit, so the owner had to search for it again.

Fix: Edit reuses the navigation state from spec 027 (`editRequestState(gameId)`),
the same path Library Edit uses. The Manage page opens that game in edit mode.
The state is router navigation state, not a URL parameter, so contextual Back keeps
working and a reload never reopens the editor by itself.

## 2. GL-23: the account is shown once

The signed-in email appeared twice on Home: in the app header (all screen sizes)
and again in a "Signed in as" pill on the Home page. The Home pill is removed; the
header remains the single place the account is shown, next to Log out. Home still
calls `/auth/me` and never shows the raw user id.

## Tests

- `random-picker-page.spec.ts`: Edit navigates with `{ state: { editGameId } }`
  for a VideoGame and a BoardGame and makes no Currently Playing request.
- `home.spec.ts`: Home no longer renders the email or the raw user id.
