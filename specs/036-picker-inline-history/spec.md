# GL-29 — Picker history and stats inline

Status: requested by the owner (2026-12-03) after reviewing GL-16 / GL-22 in QA.
Frontend only; no API, schema or migration change.

Builds on: specs/032-picker-history (rounds, suggestions, dispositions) and
specs/035-picker-stats (read-only stats).

## Problem

The Picker page linked to separate History and Stats screens, while the rows under
the Picker already showed history. The owner wants one page: history and stats
below the Picker, and Skip in a fixed place.

## Behavior

Under the Picker result, in this order:

1. **In progress**: the games already suggested in the open round of the current
   mode (newest first, excluding the current proposal), as small covers with their
   names in one horizontally scrollable row. Tapping one opens its editor (same as
   the old Previous picks Edit button). Hidden when the round has no earlier
   suggestions.
2. **Recent rounds**: the last 10 finished rounds (outcome Selected or Started
   over) across all modes, newest first. Each round is one row: the selected game's
   cover larger and outlined, then the other suggestions of that round smaller to its
   right in attempt order (skipped ones dimmed), scrolling horizontally when they do
   not fit. A Started over round has no large cover. Each row shows outcome, mode
   and end time. Open rounds are left out (the In progress row covers the current
   one). The page asks `GET /random-picker/history?limit=13`: at most one round per
   mode is open, so 13 always contains 10 finished rounds when they exist.
3. **Stats**: the spec 035 tiles and top lists, unchanged in content. Hidden while
   there are no rounds.

Recent rounds and Stats reload after Pick, Skip, Select Game and Start over; mode
switches and filter edits do not reload them.

The History and Stats buttons and the `/random-picker/history` and
`/random-picker/stats` routes are removed. The history and stats endpoints are
unchanged.

Skip and Start over move into the current pick card, directly under the game name,
so Skip stays in the same place between suggestions. Pick a game stays as the large
button above the card when there is no proposal.

## Acceptance

- No History or Stats buttons or routes; history and stats render on the Picker page.
- In progress, Recent rounds (max 10, selected large first, others smaller, horizontal
  scroll) and Stats render in that order on phone and desktop.
- Skip is the first control under the suggested game's name.
- Unit tests cover the round ordering, the 10-round limit, refresh after actions and
  the removed routes; E2E checks a selected round appears inline after Select Game.
