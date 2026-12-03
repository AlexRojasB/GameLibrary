# 028 — "Sync with Steam" for newly purchased games

Status: **Implemented** (2026-12-02). Frontend-only refinement of the Feature 011 Steam
page. No API, Core, schema, configuration or feature-flag change.

## Problem

After buying a new game on Steam, the owner had no obvious way to bring it into the
library. The existing `Preview Steam library` action already re-reads the owned-games
list on every click and marks games that are already in the library, but the result
mixes every owned game with the few new ones, so a new purchase is hard to spot.

## Behavior

1. The linked-account action is renamed `Sync with Steam` (`Syncing…` while pending).
   It calls the existing `POST /steam/library/preview`; it is still explicit and
   repeatable, and page load still never calls Steam.
2. After a successful sync, the list shows only games that were **not** already in the
   library at that sync. A status line says how many new games were found, or
   `Your library is up to date with Steam. No new games found.` when there are none.
   When some games were already imported it also says their playtime was updated
   (the existing preview refresh of `playtime_forever`, unchanged).
3. A `Show games already in my library (N)` checkbox reveals the hidden rows. They stay
   disabled with the `Already imported` label. It resets to unchecked on every sync,
   unlink and auth-subject change.
4. Games imported during the current page session stay visible (disabled, labeled) so
   the import result is readable; they are hidden on the next sync.
5. Selection, `Select all` (non-imported only, capped at 100), `Import selected`, import
   summary, deduplication by AppID and all error states are unchanged.

## Linking compatibility

The sync works with whatever Steam link the account already has (legacy link or v2).
It does not enable v2 linking, change `SecureLinkingEnabled` or touch QA configuration.

## Out of scope

Automatic/background sync, scheduled refresh, auto-import of new purchases, new API
endpoints, removal of games no longer returned by Steam.
