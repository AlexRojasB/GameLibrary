import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { AuthService } from '../../core/auth/auth.service';
import { SUPABASE_CLIENT } from '../../core/auth/supabase-client';
import { createMockSupabase, createTestSession } from '../../core/auth/testing/supabase-client.mock';

import { BoardGame } from './board-game';
import { BoardGamesList } from './board-games/board-games-list/board-games-list';
import { editRequestState } from './edit-request';
import { VideoGame } from './video-game';
import { VideoGamesList } from './video-games-list/video-games-list';

const hades: VideoGame = {
  id: 'vg-2', name: 'Hades', coverImageUrl: null, coverUploadId: null, isFamilyFriendly: false,
  acquisitionStatus: 'Owned', platformIds: [], genreIds: [], gameStatus: 'Playing', progressPercentage: 50,
  rating: 5, notes: null, minimumPlayers: null, maximumPlayers: null, createdAt: '2026-08-17T00:00:00Z',
} as VideoGame;
const celeste: VideoGame = { ...hades, id: 'vg-1', name: 'Celeste' };
const catan: BoardGame = {
  id: 'bg-1', name: 'Catan', coverImageUrl: null, coverUploadId: null, isFamilyFriendly: true,
  minimumPlayers: 3, maximumPlayers: 4, approximateDuration: 60, interactionType: 'Competitive',
  acquisitionStatus: 'Owned', rating: 4, notes: null, createdAt: '2026-08-17T00:00:00Z',
};

describe('Library Edit opens the game on its Manage page', () => {
  let harness: RouterTestingHarness;
  let router: Router;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'video-games', component: VideoGamesList },
          { path: 'board-games', component: BoardGamesList },
        ]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SUPABASE_CLIENT, useValue: createMockSupabase(createTestSession()).client },
      ],
    });
    await TestBed.inject(AuthService).initialize();
    harness = await RouterTestingHarness.create();
    router = TestBed.inject(Router);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.match(() => true).forEach((request) => { if (!request.cancelled) request.flush([]); });
  });

  function dialogTitle(): string | null | undefined {
    return (harness.routeNativeElement as HTMLElement).querySelector('dialog h2')?.textContent?.trim();
  }

  it('opens the requested video game in edit mode', async () => {
    await router.navigateByUrl('/video-games', { state: editRequestState('vg-2') });
    httpMock.expectOne((request) => request.url.endsWith('/video-games')).flush([celeste, hades]);
    harness.detectChanges();
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(dialogTitle()).toBe('Edit video game');
    const name = (harness.routeNativeElement as HTMLElement).querySelector<HTMLInputElement>('#game-form-name');
    expect(name?.value).toBe('Hades');
    // Closing returns focus to that game's card.
    const list = harness.routeDebugElement!.componentInstance as VideoGamesList;
    list.closeForm();
    expect((document.activeElement as HTMLElement | null)?.dataset['editGameId']).toBe('vg-2');
  });

  it('opens the requested board game in edit mode', async () => {
    await router.navigateByUrl('/board-games', { state: editRequestState('bg-1') });
    httpMock.expectOne((request) => request.url.endsWith('/board-games')).flush([catan]);
    harness.detectChanges();
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(dialogTitle()).toBe('Edit board game');
    expect((harness.routeNativeElement as HTMLElement).querySelector<HTMLInputElement>('#board-game-form-name')?.value).toBe('Catan');
  });

  it('explains when the requested game no longer exists and opens nothing', async () => {
    await router.navigateByUrl('/video-games', { state: editRequestState('gone') });
    httpMock.expectOne((request) => request.url.endsWith('/video-games')).flush([celeste]);
    harness.detectChanges();
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(dialogTitle()).toBeUndefined();
    expect((harness.routeNativeElement as HTMLElement).textContent).toContain('This video game no longer exists.');
  });

  it('does not open an editor on a plain visit to Manage', async () => {
    await router.navigateByUrl('/video-games');
    httpMock.expectOne((request) => request.url.endsWith('/video-games')).flush([celeste, hades]);
    harness.detectChanges();
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(dialogTitle()).toBeUndefined();
  });
});
