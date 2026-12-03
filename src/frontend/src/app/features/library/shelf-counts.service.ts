import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { forkJoin, takeUntil } from 'rxjs';

import { environment } from '../../../environments/environment';

import { AuthService } from '../../core/auth/auth.service';
import { LibraryItem } from './library';

export interface ShelfCounts {
  games: number;
  videoGames: number;
  boardGames: number;
  platforms: number;
  plays: number;
}

/**
 * GL-37: counts for the Home and Manage shortcut cards. Read from the
 * existing list endpoints (no new API). Counts are decoration: on error the
 * cards simply show no count. Cleared when the signed-in account changes.
 */
@Injectable({ providedIn: 'root' })
export class ShelfCountsService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  readonly counts = signal<ShelfCounts | null>(null);

  constructor() {
    this.auth.subjectChanges.subscribe(() => this.counts.set(null));
  }

  load(): void {
    const api = environment.apiBaseUrl;
    forkJoin({
      library: this.http.get<LibraryItem[]>(`${api}/library`, { params: { sort: 'NameAsc' } }),
      platforms: this.http.get<unknown[]>(`${api}/platforms`),
      plays: this.http.get<unknown[]>(`${api}/play-log`),
    }).pipe(takeUntil(this.auth.subjectChanges)).subscribe({
      next: ({ library, platforms, plays }) => this.counts.set({
        games: library.length,
        videoGames: library.filter((item) => item.gameType === 'VideoGame').length,
        boardGames: library.filter((item) => item.gameType === 'BoardGame').length,
        platforms: platforms.length,
        plays: plays.length,
      }),
      error: () => undefined,
    });
  }
}
