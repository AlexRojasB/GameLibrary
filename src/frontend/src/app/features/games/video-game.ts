import type { AcquisitionStatus } from './acquisition-status';
import type { CoverUpdate } from './covers/cover-types';

export type { AcquisitionStatus };

export type GameStatus = 'Backlog' | 'Playing' | 'Completed' | 'Abandoned' | 'WantToPlay';

export interface VideoGame {
  id: string;
  name: string;
  coverImageUrl: string | null;
  coverUploadId: string | null;
  isFamilyFriendly: boolean;
  acquisitionStatus: AcquisitionStatus;
  platformIds: string[];
  genreIds: string[];
  gameStatus: GameStatus | null;
  progressPercentage: number | null;
  rating: number | null;
  notes: string | null;
  createdAt: string;
  minimumPlayers: number | null;
  maximumPlayers: number | null;
  /** Set only for games imported from Steam (read-only). */
  steamAppId?: number | null;
  /** Steam playtime_forever in minutes; null = unknown (read-only, not a play log). */
  steamPlaytimeMinutes?: number | null;
}

export interface VideoGameInput {
  name: string;
  coverUpdate?: CoverUpdate;
  isFamilyFriendly: boolean;
  acquisitionStatus: AcquisitionStatus;
  platformIds: string[];
  genreIds: string[];
  gameStatus: GameStatus | null;
  progressPercentage: number | null;
  rating: number | null;
  notes: string | null;
  minimumPlayers: number | null;
  maximumPlayers: number | null;
}
