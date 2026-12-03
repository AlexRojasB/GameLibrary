import { RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { afterNextRender, Component, computed, DestroyRef, ElementRef, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { Observable, takeUntil } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { CoverImage } from '../../games/cover-image/cover-image';
import { GAME_STATUSES, GameStatusLabelPipe } from '../../games/game-status';
import { editRequestState } from '../../games/edit-request';
import type { InteractionType } from '../../games/board-game';
import { Genre } from '../../games/genres';
import { GenresService } from '../../games/genres.service';
import type { GameStatus } from '../../games/video-game';
import { Platform } from '../../platforms/platform';
import { PlatformsService } from '../../platforms/platforms.service';

import {
  RandomPickerFilters,
  RandomPickerItem,
  RandomPickerMode,
  PickerRound,
  RandomPickerState,
} from '../random-picker';
import { PickerInsights } from '../picker-insights/picker-insights';
import { PickerReel, ReelCover, ReelSpin, reelMotionAllowed } from '../picker-reel/picker-reel';
import { LibraryService } from '../../library/library.service';
import type { LibraryItem } from '../../library/library';
import { PickerRoundService } from '../picker-round.service';

const INTERACTION_TYPES: InteractionType[] = ['Cooperative', 'Competitive'];
const MODES: { value: RandomPickerMode; label: string }[] = [
  { value: 'All', label: 'All' },
  { value: 'VideoGames', label: 'Video games' },
  { value: 'BoardGames', label: 'Board games' },
];

const SKIP_FLIGHT_MS = 260;

@Component({
  selector: 'app-random-picker-page',
  imports: [CoverImage, PickerInsights, GameStatusLabelPipe, PickerReel, RouterLink],
  templateUrl: './random-picker-page.html',
  styleUrl: './random-picker-page.scss',
})
export class RandomPickerPage {
  private readonly rounds = inject(PickerRoundService);
  private readonly platformsService = inject(PlatformsService);
  private readonly genresService = inject(GenresService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private pickGeneration = 0;

  protected readonly mode = signal<RandomPickerMode>('All');
  protected readonly filters = signal<RandomPickerFilters>(emptyFilters());
  protected readonly currentResult = signal<RandomPickerItem | null>(null);
  protected readonly currentState = signal<RandomPickerState | null>(null);
  protected readonly visibleHistory = signal<RandomPickerItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly ready = signal(false);
  protected readonly proposalUnavailable = signal(false);
  protected readonly error = signal('');
  protected readonly shownLibraryEntryIds = signal<string[]>([]);
  protected readonly platforms = signal<Platform[]>([]);
  protected readonly genres = signal<Genre[]>([]);
  protected readonly filtersOpen = signal(false);
  protected readonly selectionPending = signal(false);
  // Select Game closes the round (spec 032), so its confirmation outlives the card.
  protected readonly selectedName = signal<string | null>(null);
  protected readonly selectionError = signal('');
  // Bumped after Pick, Skip, Select and Start over so Recent rounds and Stats stay current.
  protected readonly insightsVersion = signal(0);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private revealNextResult = false;
  private readonly library = inject(LibraryService);
  // GL-36: covers the roulette spins past; loaded once, only where motion is allowed.
  private readonly reelPool = signal<LibraryItem[]>([]);
  protected readonly reel = signal<ReelSpin | null>(null);
  protected readonly skipping = signal(false);
  protected readonly filterSummary = computed(() => filterSummary(this.mode(), this.filters()));
  protected readonly hasActiveFilters = computed(() => activeFilterCount(this.mode(), this.filters()) > 0);
  /** Games shown in this round, oldest first; while a spin runs, its result is not on the track yet. */
  protected readonly trackItems = computed(() => {
    const spinning = this.reel()?.result.key ?? null;
    return [...this.visibleHistory()]
      .reverse()
      .filter((item) => item.gameId !== spinning)
      .map((item): ReelCover => ({ key: item.gameId, name: item.name, coverImageUrl: item.coverImageUrl, coverUploadId: item.coverUploadId }));
  });
  protected readonly historyItems = computed(() => {
    const current = this.currentResult();
    if (current === null) {
      return this.visibleHistory();
    }
    return this.visibleHistory().filter((item) => item.libraryEntryId !== current.libraryEntryId);
  });

  protected readonly modes = MODES;
  protected readonly gameStatuses = GAME_STATUSES;
  protected readonly interactionTypes = INTERACTION_TYPES;

  constructor() {
    if (reelMotionAllowed()) this.loadReelPool();
    this.auth.subjectChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.clearLocalRound();
      this.selectionPending.set(false);
      this.selectedName.set(null);
      this.selectionError.set('');
      if (this.auth.isAuthenticated()) {
        this.mode.set('All');
        this.reloadRound();
      }
    });
    this.loadLookups();
    this.reloadRound();
  }

  protected selectGame(item: RandomPickerItem): void {
    if (this.selectionPending() || !this.ready() || this.loading()) return;
    const generation = ++this.pickGeneration;
    this.selectionPending.set(true);
    this.selectionError.set('');
    this.rounds.select(this.mode())
      .pipe(takeUntilDestroyed(this.destroyRef), takeUntil(this.auth.subjectChanges))
      .subscribe({
        next: (round) => {
          this.selectionPending.set(false);
          this.insightsVersion.update((version) => version + 1);
          if (generation !== this.pickGeneration) return;
          this.applyRound(round);
          this.selectedName.set(item.name);
        },
        error: (error: HttpErrorResponse) => {
          this.selectionPending.set(false);
          if (error.status === 401) {
            this.handleSessionExpired();
            return;
          }
          if (generation !== this.pickGeneration || this.currentResult()?.gameId !== item.gameId) return;
          this.ready.set(false);
          this.selectionError.set(error.status === 409
            ? 'This game is no longer available to select. Reload round before continuing.'
            : 'Unable to confirm selection. Check Currently Playing on Home, then reload round.');
        },
      });
  }

  protected pick(): void {
    this.sendPick(false);
  }

  // Explicit rejection: recorded as Skipped in Picker history, then the next game is drawn.
  protected skip(): void {
    if (!this.ready() || this.loading() || this.selectionPending() || this.skipping()) return;
    // Animation B: the skipped card drops toward Recent rounds before the next draw.
    if (reelMotionAllowed() && this.currentResult()) {
      this.skipping.set(true);
      const timer = setTimeout(() => {
        stopOnDestroy();
        this.sendPick(true);
      }, SKIP_FLIGHT_MS);
      const stopOnDestroy = this.destroyRef.onDestroy(() => clearTimeout(timer));
      return;
    }
    this.sendPick(true);
  }

  protected onMode(value: string): void {
    const nextMode = value as RandomPickerMode;
    if (nextMode === this.mode()) return;
    this.mode.set(nextMode);
    this.selectedName.set(null);
    this.reloadRound();
  }

  protected onRatingMin(value: string): void {
    this.patchFilters({ ratingMin: value === '' ? null : Number(value) });
  }

  protected onFamilyFriendlyOnly(checked: boolean): void {
    this.patchFilters({ familyFriendlyOnly: checked });
  }

  protected onPlayerCount(value: string): void {
    this.patchFilters({ playerCount: value === '' ? null : Number(value) });
  }

  protected onAvailableDuration(value: string): void {
    this.patchFilters({ availableDuration: value === '' ? null : Number(value) });
  }

  protected onPlatformIds(event: Event): void {
    this.patchFilters({ platformIds: selectedValues(event) });
  }

  protected onGenreIds(event: Event): void {
    this.patchFilters({ genreIds: selectedValues(event) });
  }

  protected onGameStatuses(event: Event): void {
    this.patchFilters({ gameStatuses: selectedValues(event) as GameStatus[] });
  }

  protected onInteractionTypes(event: Event): void {
    this.patchFilters({ interactionTypes: selectedValues(event) as InteractionType[] });
  }

  protected clearFilters(): void {
    if (!this.ready()) return;
    this.filters.set(filtersForMode(this.mode(), emptyFilters()));
    this.clearDisplayedResult();
    this.saveFilters();
  }

  protected toggleFilters(): void {
    this.filtersOpen.update((open) => !open);
  }

  protected resetShownHistory(): void {
    if (!this.ready() || this.loading() || this.selectionPending()) return;
    this.loading.set(true);
    this.selectedName.set(null);
    this.observeRound(this.rounds.reset(this.mode()), ++this.pickGeneration);
  }

  protected reloadRound(): void {
    this.clearLocalRound();
    this.loading.set(true);
    this.observeRound(this.rounds.load(this.mode()), ++this.pickGeneration, false);
  }

  private clearLocalRound(): void {
    this.ready.set(false);
    this.filters.set(emptyFilters());
    this.shownLibraryEntryIds.set([]);
    this.visibleHistory.set([]);
    this.clearDisplayedResult();
  }

  protected edit(item: RandomPickerItem): void {
    // Open the drawn game itself in edit mode on its Manage page (GL-11).
    void this.router.navigateByUrl(item.gameType === 'VideoGame' ? '/video-games' : '/board-games', { state: editRequestState(item.gameId) });
  }

  protected platformNames(item: RandomPickerItem): string {
    return item.platformIds.map((id) => this.platformName(id)).join(', ');
  }

  protected genreNames(item: RandomPickerItem): string {
    return item.genreIds.map((id) => this.genreName(id)).join(', ');
  }

  protected playerRange(item: RandomPickerItem): string {
    if (item.minimumPlayers === null || item.maximumPlayers === null) {
      return '';
    }
    if (item.minimumPlayers === 1 && item.maximumPlayers === 1) {
      return '1 player';
    }
    return `${item.minimumPlayers}-${item.maximumPlayers} players`;
  }

  private sendPick(skip: boolean): void {
    if (!this.ready() || this.loading() || this.selectionPending()) return;
    this.revealNextResult = true;
    const generation = ++this.pickGeneration;
    this.loading.set(true);
    this.error.set('');
    this.selectedName.set(null);

    this.observeRound(skip
      ? this.rounds.skip(this.mode())
      : this.rounds.pick(this.mode(), filtersForMode(this.mode(), this.filters())), generation);
  }

  private applyRound(round: PickerRound): void {
    this.loading.set(false);
    this.ready.set(true);
    this.filters.set(round.filters);
    this.currentState.set(round.state);
    this.currentResult.set(round.result);
    this.visibleHistory.set(round.history);
    this.shownLibraryEntryIds.set(round.shownLibraryEntryIds);
    this.proposalUnavailable.set(round.proposalUnavailable);
    this.selectionError.set('');
  }

  // recordsHistory: the request can add a suggestion or close a round, so Recent rounds and Stats reload.
  private observeRound(request: Observable<PickerRound>, generation: number, recordsHistory = true): void {
    request.pipe(takeUntilDestroyed(this.destroyRef), takeUntil(this.auth.subjectChanges)).subscribe({
      next: (round) => {
        if (recordsHistory) this.insightsVersion.update((version) => version + 1);
        if (generation !== this.pickGeneration) {
          return;
        }
        this.skipping.set(false);
        this.applyRound(round);
        if (this.revealNextResult && round.result) {
          this.revealNextResult = false;
          this.startReel(round.result);
          // Keep the round track in view while it spins, and the new card once it is shown.
          afterNextRender(() => this.revealCurrentPick(), { injector: this.injector });
        }
      },
      error: (error: HttpErrorResponse) => {
        if (generation !== this.pickGeneration) {
          return;
        }
        this.loading.set(false);
        this.skipping.set(false);
        this.ready.set(false);
        this.currentResult.set(null);
        this.reel.set(null);
        if (error.status === 401) {
          this.handleSessionExpired();
          return;
        }
        this.error.set(error.status === 409
          ? 'This round changed elsewhere. Reload round before continuing.'
          : `${this.errorMessage(error)} Reload round before continuing.`);
      },
    });
  }

  protected onReelLanded(): void {
    this.reel.set(null);
    afterNextRender(() => this.revealCurrentPick(), { injector: this.injector });
  }

  private startReel(result: RandomPickerItem): void {
    if (!reelMotionAllowed()) return;
    const type = this.mode() === 'VideoGames' ? 'VideoGame' : this.mode() === 'BoardGames' ? 'BoardGame' : null;
    const pool = this.reelPool()
      .filter((item) => item.acquisitionStatus === 'Owned' && !item.isExcludedFromPicker && (type === null || item.gameType === type))
      .map((item): ReelCover => ({ key: item.id, name: item.name, coverImageUrl: item.coverImageUrl, coverUploadId: item.coverUploadId }));
    const target: ReelCover = { key: result.gameId, name: result.name, coverImageUrl: result.coverImageUrl, coverUploadId: result.coverUploadId };
    if (pool.filter((cover) => cover.key !== target.key).length < 2) return;
    this.reel.set({ pool, result: target });
  }

  private loadReelPool(): void {
    const filters = { search: '', gameType: null, acquisitionStatuses: [], platformIds: [], genreIds: [], ratingMin: null,
      playerCount: null, interactionTypes: [], gameStatuses: [], familyFriendlyOnly: false, hidePickerExcluded: true };
    this.library.browse(filters, 'NameAsc').pipe(takeUntilDestroyed(this.destroyRef), takeUntil(this.auth.subjectChanges))
      .subscribe({ next: (items) => this.reelPool.set(items), error: () => this.reelPool.set([]) });
  }

  // GL-33: after Pick or Skip, make sure the name and Select Game are on screen (phones).
  private revealCurrentPick(): void {
    const host = this.host.nativeElement;
    const track = host.querySelector<HTMLElement>('.random-picker__track');
    const card = host.querySelector<HTMLElement>('.random-picker-card--current');
    const target = track ?? card;
    if (!target || typeof target.scrollIntoView !== 'function') return;
    // Visible enough when the round track is on screen and the Skip / Select Game row clears
    // the fixed bottom navigation.
    const trackVisible = !track || track.getBoundingClientRect().top >= 0;
    const actions = card?.querySelector<HTMLElement>('.random-picker-card__round-actions') ?? null;
    const actionsVisible = !actions || (actions.getBoundingClientRect().top >= 0
      && actions.getBoundingClientRect().bottom <= window.innerHeight - 88);
    if (trackVisible && actionsVisible) return;
    const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;
    target.scrollIntoView({ block: 'start', behavior: reduceMotion ? 'auto' : 'smooth' });
  }

  private saveFilters(): void {
    this.observeRound(this.rounds.saveFilters(this.mode(), filtersForMode(this.mode(), this.filters())), this.pickGeneration, false);
  }

  private patchFilters(patch: Partial<RandomPickerFilters>): void {
    if (!this.ready()) return;
    this.filters.update((current) => ({ ...current, ...patch }));
    this.clearDisplayedResult();
    this.saveFilters();
  }

  private clearDisplayedResult(): void {
    // Pending picks no longer describe the current filters or shown-history pool.
    this.pickGeneration++;
    this.reel.set(null);
    this.loading.set(false);
    this.currentResult.set(null);
    this.currentState.set(null);
    this.proposalUnavailable.set(false);
    this.selectionError.set('');
    this.error.set('');
  }

  private loadLookups(): void {
    this.platformsService.list().subscribe({
      next: (platforms) => this.platforms.set(platforms),
      error: (error: HttpErrorResponse) => this.handleLookupError(error),
    });
    this.genresService.list().subscribe({
      next: (genres) => this.genres.set(genres),
      error: (error: HttpErrorResponse) => this.handleLookupError(error),
    });
  }

  private platformName(id: string): string {
    return this.platforms().find((platform) => platform.id === id)?.name ?? 'Unknown platform';
  }

  private genreName(id: string): string {
    return this.genres().find((genre) => genre.id === id)?.name ?? 'Unknown genre';
  }

  private handleLookupError(error: HttpErrorResponse): void {
    if (error.status === 401) {
      this.handleSessionExpired();
      return;
    }
    this.error.set('Unable to load Random Picker data. Please try again.');
  }

  private errorMessage(error: HttpErrorResponse): string {
    if (error.status === 400) {
      const detail = serverDetail(error);
      return detail === null ? 'Invalid picker filters.' : `Invalid picker filters: ${detail}`;
    }
    return 'Unable to pick a game. Please try again.';
  }

  private handleSessionExpired(): void {
    this.auth.clearLocalSession();
    void this.router.navigateByUrl('/login');
  }
}

function emptyFilters(): RandomPickerFilters {
  return {
    platformIds: [],
    genreIds: [],
    gameStatuses: [],
    playerCount: null,
    availableDuration: null,
    interactionTypes: [],
    ratingMin: null,
    familyFriendlyOnly: false,
  };
}

function filtersForMode(mode: RandomPickerMode, current: RandomPickerFilters): RandomPickerFilters {
  const empty = { ...emptyFilters(), familyFriendlyOnly: current.familyFriendlyOnly };
  if (mode === 'VideoGames') {
    return {
      ...empty,
      platformIds: current.platformIds,
      genreIds: current.genreIds,
      gameStatuses: current.gameStatuses,
      playerCount: current.playerCount,
    };
  }
  if (mode === 'BoardGames') {
    return {
      ...empty,
      playerCount: current.playerCount,
      availableDuration: current.availableDuration,
      interactionTypes: current.interactionTypes,
    };
  }
  return {
    ...empty,
    ratingMin: current.ratingMin,
    playerCount: current.playerCount,
  };
}

function filterSummary(mode: RandomPickerMode, filters: RandomPickerFilters): string {
  const active = activeFilterCount(mode, filters);
  if (active === 0) {
    return 'No picker filters active.';
  }
  return `${active} picker filter${active === 1 ? '' : 's'} active.`;
}

function activeFilterCount(mode: RandomPickerMode, filters: RandomPickerFilters): number {
  if (mode === 'VideoGames') {
    return [
      filters.platformIds.length > 0,
      filters.genreIds.length > 0,
      filters.gameStatuses.length > 0,
      filters.playerCount !== null,
      filters.familyFriendlyOnly,
    ].filter(Boolean).length;
  }
  if (mode === 'BoardGames') {
    return [filters.playerCount !== null, filters.availableDuration !== null, filters.interactionTypes.length > 0, filters.familyFriendlyOnly].filter(Boolean).length;
  }
  return [filters.ratingMin !== null, filters.playerCount !== null, filters.familyFriendlyOnly].filter(Boolean).length;
}

function selectedValues(event: Event): string[] {
  const select = event.target as HTMLSelectElement;
  return [...select.selectedOptions].map((option) => option.value);
}

function serverDetail(error: HttpErrorResponse): string | null {
  const body = error.error as { detail?: unknown } | null;
  if (body !== null && typeof body === 'object' && typeof body.detail === 'string') {
    return body.detail;
  }
  return null;
}
