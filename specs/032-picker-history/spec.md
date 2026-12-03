# GL-16 — persistent Random Picker history (rounds, suggestions, skips, selection)

Status: DRAFT for owner review. Not approved for implementation. The open
questions at the end must be answered first; the "Proposed" answer is what this
draft assumes. Base: origin/dev `f9bee48`.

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
- **Suggestion**: one game shown by Pick / Skip / Another, numbered as the round's
  attempt 1, 2, 3...
- **Disposition** of a suggestion, the core of "don't confuse closing with
  rejecting":

  | Disposition | Set when | Counts as rejection? |
  | --- | --- | --- |
  | `Pending` | It is the current proposal | No |
  | `Skipped` | User pressed **Skip** on it | **Yes** (only this one) |
  | `Selected` | User pressed **Select Game** on it | No (acceptance) |
  | `Passed` | User pressed **Another** on it (only if Q1 keeps Another) | No |
  | `Dismissed` | Proposal cleared without a verdict: filter edit, Clear filters, Start over, or it became unavailable (deleted, excluded, Completed, no longer Owned, now Currently Playing) | No |

  Leaving the page, reloading, signing out or closing the PWA never changes a
  disposition: the suggestion stays `Pending` and is recovered on return.

## Behavior

1. **Pick** (first draw of a round) opens a round if the mode has none open, and
   records suggestion #1 as `Pending`.
2. **Skip** (new button on the current proposal, next to Select Game) marks the
   current suggestion `Skipped` and draws the next eligible unshown game in the
   same atomic operation, recorded as the next attempt `Pending`. Shown-ID and
   NO_CANDIDATES / ALL_ALREADY_SHOWN semantics are unchanged: if nothing is left,
   the skip is still recorded and the round stays open with no proposal.
3. **Select Game** on the current proposal sets Currently Playing (spec 014
   unchanged) and, in the same transaction, marks the suggestion `Selected`, sets
   the round outcome `Selected`, stamps `ended_at`, and clears that mode's current
   round (history/shown IDs/proposal; filters kept). The next Pick opens a new
   round. See Q2.
4. **Start over** closes the open round with outcome `StartedOver` (its pending
   suggestion becomes `Dismissed`) and clears the current round as today.
   Start over on a mode with no open round records nothing.
5. **Filter edits / Clear filters** keep the round open (spec 015 unchanged) and
   mark the pending suggestion `Dismissed`.
6. **Stale proposal on recovery** (spec 015 `proposalUnavailable`): the suggestion
   is marked `Dismissed` on the next mutation of that round, never `Skipped`.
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
  Selected, Dismissed, Passed). Covers reuse the existing authorized cover
  rendering; no new image storage.
- Games deleted since appear under their stored name with a "Removed from library"
  note (see Q3).
- No editing, no per-round delete in this delivery (see Q4).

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
- `game_type` (VideoGame | BoardGame), `game_name` text snapshot (Q3)
- `suggested_at`, `resolved_at` timestamptz
- `disposition` (Pending | Skipped | Selected | Passed | Dismissed, CHECK)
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
  revision; 400 if there is no pending proposal.
- `POST /random-picker/rounds/{mode}/select` `{ roundRevision, operationId }` →
  `{ round, currentlyPlaying }`. Server uses the round's own current proposal
  (client sends no game ID), revalidates eligibility/ownership as spec 014, then
  closes the round. `PUT /currently-playing` stays for compatibility; the Picker UI
  switches to the new endpoint.
- Existing pick/reset/filters endpoints gain the history side effects above; request
  and response shapes are unchanged except the round view adds
  `historyRoundId` and `attempt` of the current proposal.
- `GET /random-picker/history?cursor=&limit=20` → rounds newest first with their
  suggestions; cursor = opaque `(started_at, id)`. Owner from JWT only.

## Ready for GL-22 (not implemented here)

With dispositions stored per suggestion, GL-22 can compute directly from
`picker_suggestions` / `picker_history_rounds`:
most suggested (`count(*)` per entry), most skipped (`Skipped`), most accepted
(`Selected`), rejection rate (`Skipped / non-Pending`), attempts per decision
(`max(attempt)` of rounds with outcome Selected), plus breakdowns by mode and date.
No schema change should be needed for those.

## Product / Domain amendments (with the implementation PR)

Product Spec: add a "GL-16 persistent history" amendment that supersedes the
"history is temporary and is not persisted" rule (§24) and spec 015's "no archive
of prior rounds" for closed rounds only; introduce explicit Skip; define Select
Game as closing the round. Domain Spec: add PickerHistoryRound / PickerSuggestion
and the disposition invariants above. AGENTS.md "Random Picker" section: replace
"does not authorize completed-round archives ... or general history persistence"
with a pointer to this spec.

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

## Open questions for the owner

1. **Skip vs Another.** Proposed: rename *Another* to **Skip** (one button that
   rejects and draws the next), so every "next" is an explicit rejection. Alternative:
   keep both, Another = neutral `Passed`, Skip = `Skipped`.
2. **Does Select Game end the round?** Proposed: yes; the mode's current round is
   cleared (filters kept) and the next Pick starts a fresh round. Today (spec 015)
   Select keeps the round and its shown list.
3. **Deleted games in history.** Proposed: store the game's name at suggestion
   time so History can show "Removed from library". Alternative: store only IDs
   and show "Deleted game" (spec 015 avoided name snapshots in round state).
4. **Clearing history.** Proposed: no clear/delete in this delivery; it is
   removed only with the Library. Alternative: add a "Clear history" action now.
