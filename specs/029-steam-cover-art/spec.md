# 029 — Steam cover art by AppID (GL-14)

Status: **Implemented** (2026-12-02). Amends the Covers rule of Feature 011. No schema,
migration, frontend, configuration or feature-flag change.

> Refined 2026-12-03 by [Feature 037](../037-steam-store-cover-art/spec.md): exact store
> artwork URLs come first; the fixed AppID URLs below are the fallback.

## Problem

Feature 011 built imported-game covers from the owned-games `img_logo_url` hash:
`https://cdn.akamai.steamstatic.com/steam/apps/{appId}/{img_logo_url}.jpg`. That asset
is a small logo, `GetOwnedGames` no longer reliably returns the hash, and in practice
most imported games ended up with no cover or a poor one. The app's cover frame is 2:3
portrait, so a small landscape logo is the wrong asset.

## Behavior

1. Steam covers are addressed by AppID on Steam's public store-asset CDN:
   - portrait library capsule (2:3, 600x900):
     `https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/library_600x900_2x.jpg`
   - fallback header (460x215):
     `https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/header.jpg`
2. The API checks that the image exists with an HTTP `HEAD` (200 with an `image/*`
   content type). Portrait wins; if Steam answers 404/403/410 for it, header is tried.
   If neither exists the cover stays null.
3. An unknown result (timeout, network failure, other status) leaves the cover null so
   a later sync can try again. Lookups run before the Library lock, at most 6 at a time,
   at most 100 AppIDs per request, inside a 15-second budget; whatever is not resolved
   in budget is retried on the next sync. A failed lookup never fails preview/import.
4. Where covers are written (`Sync with Steam` preview refresh and import):
   - new imports get the resolved cover;
   - already-imported Steam games get it only when `CoverUploadId` is null **and**
     `CoverImageUrl` is null or exactly the Feature 011 legacy logo URL for the same
     AppID (`cdn.akamai.steamstatic.com/steam/apps/{appId}/{40 hex}.jpg`);
   - the write is conditional on the observed value, so a concurrent user change wins.
5. User-selected covers (manual URL, search result, upload) are never replaced. Any
   other URL, including other Steam CDN URLs a user pasted, is left untouched.
6. `img_icon_url` and `img_logo_url` are still parsed but no longer used for covers.

## Backfill

There is no migration or one-off script. Existing Steam games are upgraded by the
owner's own next `Sync with Steam` (or import), under rule 4, up to 100 per sync.
As before (Feature 011), a Steam game whose cover the user removed (both references
null) receives the Steam cover again on the next sync.

## Out of scope

SteamGridDB or other third-party artwork providers, the Steam store `appdetails` API,
automatic cover search during import, image proxying/caching, board games.
