# GL-16 — persistent Random Picker history (rounds, suggestions, skips, selection)

Status: owner-approved (2026-12-03) and implemented on this branch for review.
Base: origin/dev `f9bee48`. Decisions are recorded at the end.

Builds on: specs/015-persistent-picker-round (current-round recovery, already in
dev), specs/014-currently-playing (Select Game / Currently Playing), specs/017 and
specs/018 (Picker exclusions). Enables GL-22 (Picker statistics), which is NOT in
this scope.

## Problem

Spec 015 recovers only the three *current* rounds. Start over and Select Game
leave no trace, there is no explicit Skip, and nothing distinguishes "I rejected
this game" from "I closed the app" or "I changed filters". GL-22 needs that
distinction to compute skip/accept rates and attempts per decision.

## Vocabulary

- **Round**: one decision attempt in one mode, from its first suggestion until it
  is closed by Select Game or Start over. A round left open (user navigated away,
  closed the app) stays open and is recovered exactly as in spec 015.
- **Suggestion**: one game shown by Pick / Skip, numbered as the round's
  attempt 1, 2, 3...
- **Disposition** of a suggestion, the core of "don't confuse closing with
  rejecting":

  | Disposition | Set when | Counts as rejection? |
  | --- | --- | --- |
  | `Pending` | It is the current proposal | No |
  | `Skipped` | User pressed **Skip** on it | **Yes** (only this one) |
  | `Selected` | User pressed **Select Game** on it | No (acceptance) |
  | `Dismissed` | Proposal cleared without a verdict: filter edit, Clear filters, Start over, or it became unavailable (deleted, excluded, Completed, no longer Owned, now Currently Playing) | No |

  Leaving the page, reloading, signing out or closing the PWA never changes a
  disposition: the suggestion stays `Pending` and is recovered on return.

## Behavior

1. **Pick** (first draw of a round) opens a round if the mode has none open, and
   records suggestion #1 as `Pending`.
2. **Skip** (replaces the former *Another* button) marks the
   current suggestion `Skipped` and draws the next eligible unshown game in the
   same atomic operation, recorded as the next attempt `Pending`. Shown-ID and
   NO_CANDIDATES / ALL_ALREADY_SHOWN semantics are unchanged: if nothing is left,
   the skip is still recorded and the round stays open with no proposal.
3. **Select Game** on the current proposal sets Currently Playing (spec 014
   unchanged) and, in the same transaction, marks the suggestion `Selected`, sets
   the round outcome `Selected`, stamps `ended_at`, and clears that mode's current
   round (history/shown IDs/proposal; filters kept). The next Pick opens a new
   round.
4. **Start over** closes the open round with outcome `StartedOver` (its pending
   suggestion becomes `Dismissed`) and clears the current round as today.
   Start over on a mode with no open round records nothing.
5. **Filter edits / Clear filters** keep the round open (spec 015 unchanged) and
   mark the pending suggestion `Dismissed`.
6. **Stale proposal on recovery** (spec 015 `proposalUnavailable`): the suggestion
   is marked `Dismissed` on the next Pick, filter edit or Start over, never
   `Skipped`. Skip and Select need a current proposal (400 otherwise); Select
   revalidates it and answers 409 if it became ineligible.
7. **Leaving and returning**: no change from spec 015. The proposal and the round
   are recovered; the user can then Skip, Select or keep going. Nothing is logged.
8. Rounds never expire automatically. An open round with no activity simply stays
   open (outcome null). GL-22 may treat long-idle open rounds as abandoned when
   computing stats; that is a reporting choice, not stored state.
9. Select Game from anywhere other than the current Picker proposal (none exists
   today) would not touch Picker history.

### History screen

A read-only **History** view reachable from the Picker (link "History"):

- Newest round first, 20 per page with "Load more".
- Each round: local date/time started and ended, mode (All / Video games / Board
  games), outcome (Selected *game* / Started over / In progress), number of
  attempts, and the ordered suggestions with a small disposition label (Skipped,
  Selected, Cleared for Dismissed, Current proposal for Pending). Covers reuse the existing authorized cover
  rendering; no new image storage.
- Games deleted since appear under their stored name with a "Removed from library"
  note.
- No editing, no per-round delete and no Clear history in this delivery.

## Persistence

Two additive tables, plus one column on `picker_rounds`. No change to existing
rows or semantics; no backfill (history starts empty at deployment; currently open
rounds get a history round lazily on their next Pick/Skip).

`picker_history_rounds`
- `id` uuid PK, `library_id` FK → libraries ON DELETE CASCADE
- `mode` (All | VideoGames | BoardGames, CHECK)
- `started_at`, `ended_at` timestamptz (UTC; ended null while open)
- `outcome` null | Selected | StartedOver (CHECK; non-null iff ended_at non-null)
- `filters_json` snapshot of filters at round start (for GL-22 context)
- index `(library_id, started_at DESC)`; partial unique `(library_id, mode) WHERE
  ended_at IS NULL` → at most one open round per mode.

`picker_suggestions`
- `id` uuid PK, `round_id` FK → picker_history_rounds ON DELETE CASCADE,
  `library_id` (denormalized for owner-scoped queries and GL-22 aggregates)
- `attempt` int ≥ 1, unique `(round_id, attempt)`
- `library_entry_id`, `game_id` uuid — opaque references, **no FK**, so normal
  game deletion is never blocked (same pattern as spec 015)
- `game_type` (VideoGame | BoardGame), `game_name` text snapshot
- `suggested_at`, `resolved_at` timestamptz
- `disposition` (Pending | Skipped | Selected | Dismissed, CHECK; resolved_at set
  iff not Pending)
- index `(library_id, library_entry_id)` for per-game stats
- partial unique `(round_id) WHERE disposition = 'Pending'`; at most one Selected
  per round.

`picker_rounds.history_round_id` uuid null → the open history round for that mode.

All writes happen inside the existing `PickerRoundService.MutateAsync` /
Currently Playing transaction, after the Library-first lock and revision check, so
history can never diverge from the recovered current round. Idempotent replays of
the same operation ID return the saved state and write no duplicate rows.

## API

- `POST /random-picker/rounds/{mode}/skip` `{ roundRevision, operationId }` →
  same response shape as the durable pick (acknowledged round). 409 on stale
  revision; 400 if there is no current proposal. Uses the round's saved filters.
- `POST /random-picker/rounds/{mode}/select` `{ roundRevision, operationId }` →
  `{ round, currentlyPlaying }`. Server uses the round's own current proposal
  (client sends no game ID), revalidates eligibility/ownership as spec 014, then
  closes the round. `PUT /currently-playing` stays for compatibility; the Picker UI
  switches to the new endpoint.
- Existing pick/reset/filters endpoints gain the history side effects above; their
  request and response shapes are unchanged. The legacy non-durable pick (no
  revision/operation ID) records nothing.
- `GET /random-picker/history?cursor=&limit=20` (limit 1–50) → `{ rounds, nextCursor }`
  newest first with suggestions in attempt order; cursor = opaque
  `"{startedAtTicks}_{id}"`. Owner from JWT only; reads never create a Library.

## Ready for GL-22 (not implemented here)

With dispositions stored per suggestion, GL-22 can compute directly from
`picker_suggestions` / `picker_history_rounds`:
most suggested (`count(*)` per entry), most skipped (`Skipped`), most accepted
(`Selected`), rejection rate (`Skipped / resolved`), attempts per decision
(`max(attempt)` of rounds with outcome Selected), plus breakdowns by mode and date.
No schema change should be needed for those.

## Product / Domain / Architecture amendments

Added in this PR: Product Spec "GL-16 persistent Picker history" amendment
(supersedes §24 "not persisted" and spec 015's "no archive" for closed rounds,
renames Another to Skip, Select Game closes the round); Domain Spec PickerHistoryRound
/ PickerSuggestion invariants; Architecture note on the two tables; AGENTS.md Random
Picker section points here.

## Verification (implementation phase)

- PostgreSQL integration: each disposition transition, one open round per mode,
  Select closes + clears atomically with Currently Playing, Start over, filter
  dismissal, stale proposal dismissal, Skip with no candidates left, idempotent
  replay / 409 conflicts, owner isolation, game deletion leaves history readable,
  Library deletion cascades.
- Angular: Skip/Select buttons and pending states, History list/pagination/empty
  state, deleted-game label, 401/account change.
- One E2E: Pick → Skip → leave Picker → return (proposal recovered, still Pending)
  → Select → History shows 1 Skipped + 1 Selected, round closed.

No Steam, deployment or remote migration in this work.

## Owner decisions (2026-12-03)

1. **Skip vs Another:** rename Another to **Skip**; every "next" is an explicit
   rejection. There is no neutral "pass" disposition.
2. **Select Game closes the round:** yes. The mode's current round is cleared
   (filters kept) and the next Pick opens a new round.
3. **Deleted games:** store the name at suggestion time and show "Removed from
   library".
4. **Clear history:** not in this delivery.

## Local verification notes

PostgreSQL integration tests were run locally on PostgreSQL 16 with the
`transaction_timeout` (PostgreSQL 17+) line temporarily removed; CI runs them
unmodified on the pinned PostgreSQL 17 image. E2E runs only in CI.
