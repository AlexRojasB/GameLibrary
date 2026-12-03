import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { takeUntil } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { CoverImage } from '../../games/cover-image/cover-image';
import { PickerRoundService } from '../picker-round.service';
import { PickerGameStat, PickerStats } from '../random-picker';

type StatList = 'mostSuggested' | 'mostSkipped' | 'mostSelected';

// Read-only Picker statistics (spec 035): all-time aggregates over Picker history.
@Component({
  selector: 'app-picker-stats-page',
  imports: [CoverImage, RouterLink],
  templateUrl: './picker-stats-page.html',
  styleUrl: './picker-stats-page.scss',
})
export class PickerStatsPage {
  private readonly rounds = inject(PickerRoundService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly stats = signal<PickerStats | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal('');

  protected readonly lists: { key: StatList; title: string; empty: string }[] = [
    { key: 'mostSuggested', title: 'Most suggested', empty: 'No suggestions yet.' },
    { key: 'mostSkipped', title: 'Most skipped', empty: 'Nothing skipped yet.' },
    { key: 'mostSelected', title: 'Most selected', empty: 'Nothing selected yet.' },
  ];

  constructor() {
    this.auth.subjectChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.stats.set(null);
      if (this.auth.isAuthenticated()) this.load();
    });
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set('');
    this.rounds.stats()
      .pipe(takeUntilDestroyed(this.destroyRef), takeUntil(this.auth.subjectChanges))
      .subscribe({
        next: (stats) => {
          this.loading.set(false);
          this.stats.set(stats);
        },
        error: (error: HttpErrorResponse) => {
          this.loading.set(false);
          if (error.status === 401) {
            this.auth.clearLocalSession();
            void this.router.navigateByUrl('/login');
            return;
          }
          this.error.set('Unable to load Picker stats. Please try again.');
        },
      });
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
