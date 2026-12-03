# 037 — Exact Steam store artwork and demo fallback (GL-42)

Status: **Implemented** (2026-12-03). Refines Feature 029. No schema, migration,
frontend, configuration or feature-flag change. Approved by the owner on 2026-12-03.

## Problem

After Feature 029, 6 of 131 Steam games in QA still had no cover: four recent or
early-access games and two demo/playtest apps. Feature 029 builds fixed URLs by AppID
(`.../steam/apps/{appId}/library_600x900_2x.jpg`, then `header.jpg`). Steam stores
newer or updated artwork under hashed paths (`.../steam/apps/{appId}/{hash}/...`), so
the fixed URLs miss it. Demos and playtests have their own AppID and usually no artwork.

## Behavior

1. Artwork is asked from Steam's public store service, the same fixed endpoint and
   keyless request as spec 034, with `data_request: {"include_assets": true}`:
   `GET https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=...`.
   For each found item (`success: 1`) the API reads `assets.asset_url_format` and the
   file names `library_capsule_2x` (else `library_capsule`) and `header`, plus
   `related_items.parent_appid` when Steam reports one.
2. A store URL is accepted only when the format is exactly
   `steam/apps/{same appId}/[segments/]${FILENAME}[?t=digits]` and the file name is a
   plain `.jpg/.jpeg/.png` path without `..`. It becomes
   `https://shared.akamai.steamstatic.com/store_item_assets/` + format with the file name.
   Anything else is dropped.
3. Order for each AppID: store portrait, then store header, then the Feature 029 fixed
   URLs checked with `HEAD`. If none of these gives a cover and Steam reported a parent
   (the full game of a demo or playtest), the same order is applied to the parent and
   its cover is used. A demo with its own artwork keeps it.
4. One batch call for the AppIDs being looked up, plus one for their parents, inside the
   existing Feature 029 limits (100 AppIDs per request, 15 s budget). A failed, slow,
   oversized (>1 MiB) or malformed store answer leaves those AppIDs to the fixed-URL
   fallback; nothing fails the sync or import.
5. Write rules are unchanged from Feature 029: only covers that are empty or the legacy
   Steam logo URL are filled, and a user-selected cover is never replaced.

## Out of scope

Replacing covers already filled by Feature 029, re-checking covers that already exist,
third-party artwork providers, linking a demo to its full game in the Library.
