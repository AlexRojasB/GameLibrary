# 034 — Steam demos: excluded by default, explicit opt-in (GL-19)

Status: **Implemented** (2026-12-03). Refines Feature 011 import and Feature 028 sync.
No schema, migration, configuration or feature-flag change.

## Owner decision

Recorded in the project backlog (GL-19) and the earlier Steam iteration notes: demos
are excluded from Steam import by default, the owner can include them with an explicit
option, Steam metadata identifies them when possible, and a demo must never be confused
with the full game.

## Classification

1. Source of truth is Steam's public store service
   `GET https://api.steampowered.com/IStoreBrowseService/GetItems/v1/` with
   `input_json={"ids":[{"appid":N},...],"context":{"language":"english","country_code":"US"},"data_request":{}}`.
   Fixed host; only AppIDs are caller-supplied; no Web API key is sent. An item with
   `success: 1` and `type: 1` is a demo; any other `type` of a found item is not.
2. Batches of at most 100 AppIDs, 3 in parallel, 10 s total budget per request. A
   non-200 status, network failure, timeout, oversized (>1 MiB) or malformed payload,
   an item Steam does not find (`success != 1`) or an item without `type` is **unknown**.
3. **Safe fallback** for unknown AppIDs: the name. A name containing the standalone word
   `demo` (case-insensitive, letters/digits must not touch it) is a demo, so
   `Tavernia Demo`, `Foo (Demo)` and `DEMO: Foo` are demos while `Demolition`,
   `Demon's Souls`, `Democracy` and `Pandemonium` are not. A fallback can only hide an
   app behind the opt-in; it never deletes, drops or rejects anything, and a lookup
   failure never fails the sync or import.
4. A demo has its own AppID, so it is never merged with or deduplicated against the
   full game. Deduplication stays by AppID.

## API

- `POST /steam/library/preview`: each candidate gains `isDemo` (boolean).
- `POST /steam/library/import`: request gains optional `includeDemos` (default `false`).
  The backend reclassifies the selected AppIDs that are not already in the Library;
  with `includeDemos: false` a demo is not created and is reported in the new response
  list `excludedDemos`. Lookups for artwork and genres skip excluded demos. With
  `includeDemos: true` a demo is imported exactly like any other Steam game (Owned,
  Steam platform, cover, genres, playtime) and its classification is not looked up.
- A demo already in the Library is reported as `alreadyImported` (never excluded); its
  playtime, empty cover and empty genres are refreshed as before. Nothing is removed.

## UI (Manage → Steam library)

- After a sync, demos that are not in the Library are hidden from the list, from the
  "N games … not in your library yet" count and from `Select all`, and cannot be selected.
- When the sync found new demos, an `Include demos (N)` checkbox (unchecked) and the hint
  `N demos are hidden. Demos are not imported unless you include them.` appear.
  Checking it shows the demos with a `Demo` badge and makes them selectable; the import
  then sends `includeDemos: true`. Unchecking it hides them and drops them from the
  selection. It resets on unlink and account change, and is kept across syncs.
- The import summary adds `Demos not imported: N` when the backend excluded any.

## Out of scope

Removing or relabeling demos imported before this feature, a persistent setting,
DLC/soundtrack/tool filtering, linking a demo to its full game.
