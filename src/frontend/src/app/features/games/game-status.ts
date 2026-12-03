import { Pipe, PipeTransform } from '@angular/core';

import type { GameStatus } from './video-game';

export const GAME_STATUSES: readonly GameStatus[] = ['Backlog', 'Playing', 'Completed', 'Abandoned', 'WantToPlay'];

// API values stay as they are; only the text people read changes.
const LABELS: Record<GameStatus, string> = {
  Backlog: 'Backlog',
  Playing: 'Playing',
  Completed: 'Completed',
  Abandoned: 'Abandoned',
  WantToPlay: 'Want to play',
};

export function gameStatusLabel(status: GameStatus | null | undefined): string {
  return status ? (LABELS[status] ?? status) : '';
}

@Pipe({ name: 'gameStatusLabel' })
export class GameStatusLabelPipe implements PipeTransform {
  transform(status: GameStatus | null | undefined): string {
    return gameStatusLabel(status);
  }
}
