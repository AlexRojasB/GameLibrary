import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { takeUntil } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { CoverImage } from '../../games/cover-image/cover-image';
import { PickerRoundService } from '../picker-round.service';
import { PickerHistoryRound, PickerSuggestionDisposition, RandomPickerMode } from '../random-picker';

const MODE_LABELS: Record<RandomPickerMode, string> = { All: 'All', VideoGames: 'Video games', BoardGames: 'Board games' };
const DISPOSITION_LABELS: Record<PickerSuggestionDisposition, string> = {
  Pending: 'Current proposal',
  Skipped: 'Skipped',
  Selected: 'Selected',
  Dismissed: 'Cleared',
};

// Read-only Picker history (spec 032): rounds newest first, suggestions in attempt order.
@Component({
  selector: 'app-picker-history-page',
  imports: [CoverImage, DatePipe, RouterLink],
  templateUrl: './picker-history-page.html',
  styleUrl: './picker-history-page.scss',
})
export class PickerHistoryPage {
  private readonly rounds = inject(PickerRoundService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly items = signal<PickerHistoryRound[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly loaded = signal(false);
  protected readonly error = signal('');

  constructor() {
    this.auth.subjectChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.items.set([]);
      this.nextCursor.set(null);
      this.loaded.set(false);
      if (this.auth.isAuthenticated()) this.load(null);
    });
    this.load(null);
  }

  protected loadMore(): void {
    const cursor = this.nextCursor();
    if (cursor !== null && !this.loading()) this.load(cursor);
  }

  protected retry(): void {
    this.load(this.loaded() ? this.nextCursor() : null);
  }

  protected modeLabel(mode: RandomPickerMode): string {
    return MODE_LABELS[mode];
  }

  protected dispositionLabel(disposition: PickerSuggestionDisposition): string {
    return DISPOSITION_LABELS[disposition];
  }

  protected outcomeLabel(round: PickerHistoryRound): string {
    if (round.outcome === 'Selected') {
      const selected = round.suggestions.find((s) => s.disposition === 'Selected');
      return selected ? `Selected ${selected.name}` : 'Selected';
    }
    return round.outcome === 'StartedOver' ? 'Started over' : 'In progress';
  }

  protected attemptsLabel(round: PickerHistoryRound): string {
    const count = round.suggestions.length;
    return `${count} suggestion${count === 1 ? '' : 's'}`;
  }

  private load(cursor: string | null): void {
    this.loading.set(true);
    this.error.set('');
    this.rounds.history(cursor)
      .pipe(takeUntilDestroyed(this.destroyRef), takeUntil(this.auth.subjectChanges))
      .subscribe({
        next: (page) => {
          this.loading.set(false);
          this.loaded.set(true);
          this.items.update((current) => (cursor === null ? page.rounds : [...current, ...page.rounds]));
          this.nextCursor.set(page.nextCursor);
        },
        error: (error: HttpErrorResponse) => {
          this.loading.set(false);
          if (error.status === 401) {
            this.auth.clearLocalSession();
            void this.router.navigateByUrl('/login');
            return;
          }
          this.error.set('Unable to load Picker history. Please try again.');
        },
      });
  }
}
