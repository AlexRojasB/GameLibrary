import type { InteractionType } from '../games/board-game';
import type { GameStatus } from '../games/video-game';
import type { CoverReference } from '../games/covers/cover-types';

export type RandomPickerMode = 'VideoGames' | 'BoardGames' | 'All';
export type RandomPickerState = 'SUCCESS' | 'NO_CANDIDATES' | 'ALL_ALREADY_SHOWN';
export type RandomPickerGameType = 'VideoGame' | 'BoardGame';

export interface RandomPickerFilters {
  platformIds: string[];
  genreIds: string[];
  gameStatuses: GameStatus[];
  playerCount: number | null;
  availableDuration: number | null;
  interactionTypes: InteractionType[];
  ratingMin: number | null;
  familyFriendlyOnly: boolean;
}

export interface RandomPickerPickRequest extends RandomPickerFilters {
  mode: RandomPickerMode;
  shownLibraryEntryIds: string[];
}

export interface RandomPickerPickResponse {
  state: RandomPickerState | null;
  result: RandomPickerItem | null;
  round?: PickerRound;
}

export interface PickerRound {
  mode: RandomPickerMode;
  revision: number;
  filters: RandomPickerFilters;
  state: RandomPickerState | null;
  result: RandomPickerItem | null;
  history: RandomPickerItem[];
  shownLibraryEntryIds: string[];
  proposalUnavailable: boolean;
}

export interface RandomPickerItem extends CoverReference {
  libraryEntryId: string;
  gameId: string;
  gameType: RandomPickerGameType;
  name: string;
  isFamilyFriendly: boolean;
  rating: number | null;
  notes: string | null;
  platformIds: string[];
  genreIds: string[];
  gameStatus: GameStatus | null;
  progressPercentage: number | null;
  minimumPlayers: number | null;
  maximumPlayers: number | null;
  approximateDuration: number | null;
  interactionType: InteractionType | null;
}

export interface PickerSelectResponse {
  round: PickerRound;
}

// Spec 032: only Skipped is a rejection; Dismissed = cleared without a verdict.
export type PickerSuggestionDisposition = 'Pending' | 'Skipped' | 'Selected' | 'Dismissed';
export type PickerRoundOutcome = 'Selected' | 'StartedOver';

export interface PickerHistorySuggestion extends CoverReference {
  attempt: number;
  libraryEntryId: string;
  gameId: string;
  gameType: RandomPickerGameType;
  name: string;
  removed: boolean;
  suggestedAt: string;
  resolvedAt: string | null;
  disposition: PickerSuggestionDisposition;
}

export interface PickerHistoryRound {
  id: string;
  mode: RandomPickerMode;
  startedAt: string;
  endedAt: string | null;
  outcome: PickerRoundOutcome | null;
  suggestions: PickerHistorySuggestion[];
}

export interface PickerHistoryPage {
  rounds: PickerHistoryRound[];
  nextCursor: string | null;
}

// Spec 035 (GL-22): read-only Picker statistics.
export interface PickerGameStat extends CoverReference {
  libraryEntryId: string;
  gameId: string;
  gameType: RandomPickerGameType;
  name: string;
  removed: boolean;
  suggested: number;
  skipped: number;
  selected: number;
}

export interface PickerStats {
  rounds: number;
  decidedRounds: number;
  startedOverRounds: number;
  openRounds: number;
  suggestions: number;
  skips: number;
  selections: number;
  skipRate: number | null;
  averageAttemptsPerDecision: number | null;
  firstPickRate: number | null;
  mostSuggested: PickerGameStat[];
  mostSkipped: PickerGameStat[];
  mostSelected: PickerGameStat[];
}
