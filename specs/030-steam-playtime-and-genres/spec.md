# 030 — Steam playtime display and Steam genres (GL-26, GL-20)

Status: **Implemented** (2026-12-02). Amends Feature 011 (Import Model `GenreIds = []`
and acceptance criterion Import 8). No schema, migration, configuration or
feature-flag change.

## GL-26 — Show Steam playtime per game

Feature 011 already stores Steam `playtime_forever` on
`LibraryEntry.SteamPlaytimeMinutes` (null when Steam omits it) and refreshes it on
every `Sync with Steam` (preview) and import. The UI only showed raw minutes in the
sync preview.

1. `GET /video-games`, `POST/PUT /video-games` responses and `GET /library` items add two
   read-only fields: `steamAppId` (null for games not imported from Steam) and
   `steamPlaytimeMinutes` (null = unknown). They are not accepted on writes; unknown
   request properties keep their existing handling.
2. Display text (Manage → Video games list, Library video game cards, Steam sync
   preview candidates):
   - not a Steam game: nothing shown;
   - `null`: "Steam playtime unknown";
   - `0`: "Not played on Steam";
   - 1–59: "N min on Steam";
   - 60 or more: hours rounded to one decimal, e.g. "12.6 h on Steam" ("2 h" when whole).
3. Steam playtime is reference data only. It never creates, edits or replaces Play Log
   entries, and manual logs never change it (Feature 011 rules unchanged).
4. Updating stays as in Feature 011: `Sync with Steam` refreshes the stored total from
   non-null Steam values; a missing value keeps the stored one.

## GL-20 — Map Steam genres to the internal catalog

Steam's owned-games API returns no genres. Genres come from the public Steam store
endpoint `https://store.steampowered.com/api/appdetails?appids={appId}&filters=genres&l=english`
(fixed host, one AppID per request, no API key).

### Mapping

Only Steam store genres that mean the same as a catalog genre are mapped, by Steam
genre id (language independent), with the English description as fallback:

| Steam id | Steam genre | Catalog genre |
| --- | --- | --- |
| 1 | Action | Action |
| 2 | Strategy | Strategy |
| 3 | RPG | RPG |
| 9 | Racing | Racing |
| 18 | Sports | Sports |
| 25 | Adventure | Adventure |
| 28 | Simulation | Simulation |

Ambiguous and unknown labels are ignored: Indie, Casual, Free to Play, Early Access,
Massively Multiplayer, non-game labels (Utilities, Design & Illustration, …) and any
id/description not in the table. A game whose Steam genres all fall outside the table
gets **no** genres; it is never put in "Other", because "Other" is the user's choice.
Shooter, Platformer, Puzzle, Horror, Rhythm, Party and Fighting are Steam *tags*, not
store genres; tags are out of scope.

### Where genres are written

1. New imports receive the mapped genres.
2. Already-imported Steam games receive them on `Sync with Steam` or import **only when
   the game has no genres at all**. The insert re-checks "no genres" in the same SQL
   statement (`INSERT … WHERE NOT EXISTS … ON CONFLICT DO NOTHING`), so genres a user
   picked are never replaced or added to, even under a concurrent edit.
3. Writes are scoped to the caller's Library (same lookup and lock as Feature 011).
4. As with Steam covers (Feature 029), a Steam game whose genres the user cleared
   completely gets Steam's genres again on the next sync.

### Lookup limits and failures

- Lookups run before the Library lock, in parallel with cover lookups, at most 4 at a
  time, at most 100 AppIDs per request, inside a 15-second budget. New imports are
  looked up first; existing genre-less games follow in random order so a capped sync
  does not keep retrying the same games.
- HTTP 200 with `success:false`, or data without genres, is a known empty result.
- Any other status (including 429 rate limiting), timeouts, network failures,
  responses over 64 KiB and malformed or mismatched JSON are **unknown**: nothing is
  written and a later sync tries again. A failed lookup never fails preview or import.
- E2E mode uses fixed fixture genres and never contacts Steam.

## Out of scope

Steam tags/categories, SteamSpy or other third-party providers, a new genre catalog
entry, per-genre user preferences, playtime statistics, converting Steam playtime to
Play Log entries, board games.

## Verification

- Core: `SteamGenreMappingTests` (mapping table, ignored labels, id over description,
  distinct catalog order, never Other).
- API: `SteamStoreGenresTests` (fixed URL, parsing, known-empty vs unknown, size cap,
  status codes), `SteamEndpointTests` region "Steam genres (spec 030)" (import mapping,
  unknown then later sync fill, user genres never replaced, two-library isolation,
  playtime fields incl. unknown vs zero and refresh on sync).
- Angular: `steam-playtime.spec.ts`, Video games list, Library page and Steam page specs.
