# GL-22 — Random Picker statistics

Status: owner asked to start GL-22 (2026-12-03); implemented on this branch for
review. The stat choices below are the proposed defaults and can be adjusted in
review. Base: origin/dev `9cdedc4`.

Builds on: specs/032-picker-history (GL-16 persistent history: rounds, numbered
suggestions, dispositions Pending / Skipped / Selected / Dismissed).

## Problem

Spec 032 stores every Picker round and how each suggestion ended, but the only
way to read it is round by round on the History screen. The backlog item asks for
the aggregate view: which games are suggested, skipped and accepted most, how often
suggestions are rejected, and how many attempts a decision takes.

## Definitions

All figures are all-time, for the signed-in Library, across every Picker mode
(All, Video games, Board games). They are computed on read from
`picker_history_rounds` and `picker_suggestions`; nothing new is stored.

| Stat | Definition |
| --- | --- |
| Rounds | Number of history rounds. Split into **Decided** (outcome Selected), **Started over** (outcome StartedOver) and **In progress** (still open). |
| Suggestions | Number of suggestions shown, any disposition. |
| Skip rate | `Skipped / (Skipped + Selected)`: of the suggestions that got an explicit verdict, the share that was rejected. Pending and Dismissed are not verdicts (spec 032: closing, filter edits and Start over are never rejections), so they are left out. Null when there is no verdict yet. |
| Attempts per decision | Average attempt number of the Selected suggestion over Decided rounds, i.e. how many games were shown until one was accepted. Null when no round is decided. |
| First-pick acceptance | Share of Decided rounds where the first suggestion was selected. Null when no round is decided. |
| Most suggested | Top 5 games by number of suggestions. |
| Most skipped | Top 5 games by Skipped count (games never skipped are left out), each with its suggestion count. |
| Most selected | Top 5 games by Selected count (games never selected are left out). |

A game is identified by its library entry. Lists show the game's current name and
cover; a game deleted since shows its most recent stored name and "Removed from
library" (same rule as the History screen). Ties are broken by suggestion count,
then name.

Open rounds are reported as In progress and are not treated as abandoned: spec 032
gives no expiry, and an open round's Skipped suggestions are real rejections that
already count in the skip rate.

## Screen

A read-only **Stats** page at `/random-picker/stats`, linked from the Picker
(next to History) and from the History page.

- Summary tiles: Rounds (with Decided / Started over / In progress), Suggestions,
  Skip rate, Attempts per decision, First-pick acceptance. Rates are shown as whole
  percentages, the average with one decimal; null shows "—".
- Three lists: Most suggested, Most skipped, Most selected, each with cover, name
  and counts.
- Empty state when there are no rounds yet, pointing back to the Picker.
- 401 clears the session and goes to login; other errors show Try again. Account
  change reloads.

## API

`GET /random-picker/stats` → owner from JWT only, `Cache-Control: private,
no-store`, never creates a Library (a user without one gets all zeros, nulls and
empty lists).

```json
{
  "rounds": 12, "decidedRounds": 8, "startedOverRounds": 3, "openRounds": 1,
  "suggestions": 41, "skips": 25, "selections": 8,
  "skipRate": 0.7576, "averageAttemptsPerDecision": 3.5, "firstPickRate": 0.25,
  "mostSuggested": [PickerGameStat], "mostSkipped": [...], "mostSelected": [...]
}
```

`PickerGameStat`: `libraryEntryId, gameId, gameType, name, coverImageUrl,
coverUploadId, removed, suggested, skipped, selected`.

## Out of scope

Date ranges, per-mode breakdowns, charts, per-game stats on the game detail page,
exporting, clearing history, and treating long-idle rounds as abandoned. Any of
these can follow if wanted.

## Product / Domain / Architecture amendments

Product Spec: GL-22 amendment authorizing the read-only Stats view (lifts the
"statistics remain unauthorized" note for Picker history only). Architecture: one
read-only aggregate endpoint over the spec 032 tables, no schema change, no new
dependency. AGENTS.md Random Picker section points here.

## Verification

- PostgreSQL integration: empty user (no Library created), skip rate excludes
  Dismissed/Pending, attempts per decision and first-pick rate, top lists ordering
  and exclusion of zero counts, removed game keeps stored name, owner isolation,
  401 without a token.
- Angular: tiles and lists render with formatting, null rates show "—", empty
  state, error + retry, 401 redirect.
- No E2E (read-only aggregate of data already covered by spec 032's E2E), no
  migration, no Steam or deployment change.

## Local verification notes

PickerStats and PickerHistory integration tests (11) passed locally on PostgreSQL
16 with the `transaction_timeout` (PostgreSQL 17+) line temporarily removed; CI
runs them unmodified on PostgreSQL 17. Angular: 724 tests, lint and production
build pass (the two existing budget warnings are unchanged from dev).
