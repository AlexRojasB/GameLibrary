import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, DestroyRef, effect, inject, input, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { takeUntil } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { CoverImage } from '../../games/cover-image/cover-image';
import { PickerRoundService } from '../picker-round.service';
import {
  PickerGameStat, PickerHistoryRound, PickerHistorySuggestion, PickerStats, RandomPickerItem, RandomPickerMode,
} from '../random-picker';

type StatList = 'mostSuggested' | 'mostSkipped' | 'mostSelected';

// Finished rounds shown under the Picker. At most one round per mode is open, so
// asking for RECENT_ROUNDS + 3 always leaves RECENT_ROUNDS finished ones.
const RECENT_ROUNDS = 10;
const OPEN_ROUND_SLACK = 3;
const MODE_LABELS: Record<RandomPickerMode, string> = { All: 'All', VideoGames: 'Video games', BoardGames: 'Board games' };

export interface RecentRound {
  id: string;
  mode: RandomPickerMode;
  endedAt: string | null;
  selected: PickerHistorySuggestion | null;
  others: PickerHistorySuggestion[];
}

// GL-29: the open round's earlier suggestions, the last finished Picker rounds (spec 032 data) and the all-time stats
// (spec 035) shown inline under the Picker instead of on separate screens.
@Component({
  selector: 'app-picker-insights',
  imports: [CoverImage, DatePipe],
  templateUrl: './picker-insights.html',
  styleUrl: './picker-insights.scss',
})
export class PickerInsights {
  private readonly rounds = inject(PickerRoundService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private generation = 0;

  /** Bump to reload after the Picker records something new. */
  readonly refresh = input(0);
  /** Games already suggested in the open round of the current mode (newest first). */
  readonly inProgress = input<RandomPickerItem[]>([]);
  readonly editGame = output<RandomPickerItem>();

  protected readonly recent = signal<RecentRound[]>([]);
  protected readonly stats = signal<PickerStats | null>(null);
  protected readonly loaded = signal(false);
  protected readonly error = signal('');

  protected readonly lists: { key: StatList; title: string; empty: string }[] = [
    { key: 'mostSuggested', title: 'Most suggested', empty: 'No suggestions yet.' },
    { key: 'mostSkipped', title: 'Most skipped', empty: 'Nothing skipped yet.' },
    { key: 'mostSelected', title: 'Most selected', empty: 'Nothing selected yet.' },
  ];

  constructor() {
    effect(() => {
      this.refresh();
      untracked(() => this.load());
    });
  }

  protected load(): void {
    const generation = ++this.generation;
    this.error.set('');
    const done = { history: false, stats: false };
    const fail = (error: HttpErrorResponse) => {
      if (generation !== this.generation) return;
      if (error.status === 401) {
        this.auth.clearLocalSession();
        void this.router.navigateByUrl('/login');
        return;
      }
      this.error.set('Unable to load Picker history and stats. Please try again.');
    };
    const finish = (part: keyof typeof done) => {
      done[part] = true;
      if (done.history && done.stats) this.loaded.set(true);
    };

    this.rounds.history(RECENT_ROUNDS + OPEN_ROUND_SLACK)
      .pipe(takeUntilDestroyed(this.destroyRef), takeUntil(this.auth.subjectChanges))
      .subscribe({
        next: (page) => {
          if (generation !== this.generation) return;
          this.recent.set(recentRounds(page.rounds));
          finish('history');
        },
        error: fail,
      });
    this.rounds.stats()
      .pipe(takeUntilDestroyed(this.destroyRef), takeUntil(this.auth.subjectChanges))
      .subscribe({
        next: (stats) => {
          if (generation !== this.generation) return;
          this.stats.set(stats);
          finish('stats');
        },
        error: fail,
      });
  }

  protected modeLabel(mode: RandomPickerMode): string {
    return MODE_LABELS[mode];
  }

  protected percent(value: number | null): string {
    return value === null ? '—' : `${Math.round(value * 100)}%`;
  }

  protected average(value: number | null): string {
    return value === null ? '—' : value.toFixed(1);
  }

  protected countsLabel(list: StatList, game: PickerGameStat): string {
    const plural = (n: number, word: string) => `${n} ${word}${n === 1 ? '' : 's'}`;
    switch (list) {
      case 'mostSkipped':
        return `Skipped ${plural(game.skipped, 'time')} of ${plural(game.suggested, 'suggestion')}`;
      case 'mostSelected':
        return `Selected ${plural(game.selected, 'time')} of ${plural(game.suggested, 'suggestion')}`;
      default:
        return `${plural(game.suggested, 'suggestion')} · ${game.skipped} skipped · ${game.selected} selected`;
    }
  }
}

export function recentRounds(rounds: PickerHistoryRound[]): RecentRound[] {
  return rounds
    .filter((round) => round.outcome !== null && round.suggestions.length > 0)
    .slice(0, RECENT_ROUNDS)
    .map((round) => {
      const selected = round.suggestions.find((s) => s.disposition === 'Selected') ?? null;
      return {
        id: round.id,
        mode: round.mode,
        endedAt: round.endedAt,
        selected,
        others: round.suggestions.filter((s) => s !== selected),
      };
    });
}
