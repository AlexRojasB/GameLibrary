import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { AuthService } from '../../../core/auth/auth.service';
import { SUPABASE_CLIENT } from '../../../core/auth/supabase-client';
import { createMockSupabase, createTestSession } from '../../../core/auth/testing/supabase-client.mock';
import { PickerGameStat, PickerHistoryRound, PickerHistorySuggestion, PickerStats, RandomPickerItem } from '../random-picker';
import { PickerInsights } from './picker-insights';

@Component({ template: '' })
class DestinationStub {}

function game(name: string, patch: Partial<PickerGameStat> = {}): PickerGameStat {
  return {
    libraryEntryId: `entry-${name}`, gameId: `game-${name}`, gameType: 'BoardGame', name,
    coverImageUrl: null, coverUploadId: null, removed: false, suggested: 3, skipped: 2, selected: 1, ...patch,
  };
}
function suggestion(attempt: number, patch: Partial<PickerHistorySuggestion> = {}): PickerHistorySuggestion {
  return {
    attempt, libraryEntryId: `entry-${attempt}`, gameId: `game-${attempt}`, gameType: 'BoardGame',
    name: `Game ${attempt}`, coverImageUrl: null, coverUploadId: null, removed: false,
    suggestedAt: '2026-12-02T20:00:00Z', resolvedAt: '2026-12-02T20:01:00Z', disposition: 'Skipped', ...patch,
  };
}
function historyRound(id: string, patch: Partial<PickerHistoryRound> = {}): PickerHistoryRound {
  return {
    id, mode: 'BoardGames', startedAt: '2026-12-02T20:00:00Z', endedAt: '2026-12-02T20:05:00Z', outcome: 'Selected',
    suggestions: [suggestion(1), suggestion(2), suggestion(3, { disposition: 'Selected', name: 'Pandemic' })], ...patch,
  };
}
function stats(patch: Partial<PickerStats> = {}): PickerStats {
  return {
    rounds: 12, decidedRounds: 8, startedOverRounds: 3, openRounds: 1, suggestions: 41, skips: 25, selections: 8,
    skipRate: 0.7576, averageAttemptsPerDecision: 3.5, firstPickRate: 0.25,
    mostSuggested: [game('Catan', { suggested: 6 }), game('Gone', { removed: true })],
    mostSkipped: [game('Catan', { suggested: 6, skipped: 5 })],
    mostSelected: [game('Pandemic', { suggested: 1, skipped: 0, selected: 1 })],
    ...patch,
  };
}

describe('PickerInsights', () => {
  let fixture: ComponentFixture<PickerInsights>;
  let http: HttpTestingController;

  beforeEach(async () => {
    const mock = createMockSupabase(createTestSession());
    TestBed.configureTestingModule({
      imports: [PickerInsights],
      providers: [provideHttpClient(), provideHttpClientTesting(),
        provideRouter(['login'].map(path => ({ path, component: DestinationStub }))),
        { provide: SUPABASE_CLIENT, useValue: mock.client }],
    });
    await TestBed.inject(AuthService).initialize();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PickerInsights);
    fixture.detectChanges();
  });
  afterEach(() => http.verify());

  function el() { return fixture.nativeElement as HTMLElement; }
  function request() { return http.expectOne(r => r.url.endsWith('/random-picker/stats')); }
  function history(rounds: PickerHistoryRound[] = []) {
    const req = http.expectOne(r => r.url.includes('/random-picker/history'));
    expect(req.request.urlWithParams).toMatch(/\/random-picker\/history\?limit=13$/);
    req.flush({ rounds, nextCursor: null });
  }

  it('shows only the empty Recent rounds hint when there are no rounds', () => {
    history();
    request().flush(stats({ rounds: 0, suggestions: 0, skipRate: null, averageAttemptsPerDecision: null, firstPickRate: null,
      mostSuggested: [], mostSkipped: [], mostSelected: [] }));
    fixture.detectChanges();
    expect(el().textContent).toContain('Finished rounds will appear here');
    expect(el().querySelectorAll('.picker-stats__tile')).toHaveLength(0);
    expect(el().querySelector('[aria-label="In progress"]')).toBeNull();
  });

  it('shows the last 10 finished rounds, selected game first and larger, skipped ones after it', () => {
    const open = historyRound('open', { outcome: null, endedAt: null, suggestions: [suggestion(1, { disposition: 'Pending' })] });
    const startedOver = historyRound('over', { outcome: 'StartedOver', mode: 'VideoGames',
      suggestions: [suggestion(1), suggestion(2, { disposition: 'Dismissed' })] });
    const older = Array.from({ length: 10 }, (_, i) => historyRound(`r${i}`));
    history([open, historyRound('latest'), startedOver, ...older]);
    request().flush(stats());
    fixture.detectChanges();

    const rounds = el().querySelectorAll('.picker-insights__round');
    expect(rounds).toHaveLength(10);
    const latest = rounds[0];
    expect(latest.getAttribute('aria-label')).toBe('Selected Pandemic round');
    const games = [...latest.querySelectorAll('.picker-insights__game')];
    const names = games.map(g => g.querySelector('.picker-insights__name')?.textContent?.trim());
    expect(names).toEqual(['Pandemic', 'Game 1', 'Game 2']);
    expect(games[0].classList).toContain('picker-insights__game--selected');
    expect(games[1].classList).toContain('picker-insights__game--skipped');
    expect(rounds[1].getAttribute('aria-label')).toBe('Started over round');
    expect(rounds[1].textContent).toContain('Video games');
    expect(rounds[1].querySelector('.picker-insights__game--selected')).toBeNull();
  });

  it('shows the open round suggestions as a small In progress row that opens Edit', () => {
    const item = { libraryEntryId: 'e9', gameId: 'g9', gameType: 'VideoGame', name: 'Hades' } as RandomPickerItem;
    fixture.componentRef.setInput('inProgress', [item]);
    const edits: RandomPickerItem[] = [];
    fixture.componentInstance.editGame.subscribe(e => edits.push(e));
    fixture.detectChanges();
    const row = el().querySelector('[aria-label="In progress"]')!;
    expect(row.textContent).toContain('Hades');
    (row.querySelector('button') as HTMLButtonElement).click();
    expect(edits).toEqual([item]);
    history();
    request().flush(stats());
  });

  it('reloads history and stats when refresh changes', () => {
    history();
    request().flush(stats());
    fixture.componentRef.setInput('refresh', 1);
    fixture.detectChanges();
    history([historyRound('new')]);
    request().flush(stats());
    fixture.detectChanges();
    expect(el().querySelectorAll('.picker-insights__round')).toHaveLength(1);
  });

  it('renders summary tiles with formatted rates and the three top lists', () => {
    history();
    request().flush(stats());
    fixture.detectChanges();
    const tiles = [...el().querySelectorAll('.picker-stats__tile')].map(t => t.textContent ?? '');
    expect(tiles).toHaveLength(5);
    expect(tiles[0]).toContain('12');
    expect(tiles[0]).toContain('8 decided · 3 started over · 1 in progress');
    expect(tiles[1]).toContain('25 skipped · 8 selected');
    expect(tiles[2]).toContain('76%');
    expect(tiles[3]).toContain('3.5');
    expect(tiles[4]).toContain('25%');

    const lists = el().querySelectorAll('.picker-stats__list');
    expect(lists).toHaveLength(3);
    expect(lists[0].textContent).toContain('Most suggested');
    expect(lists[0].textContent).toContain('6 suggestions · 2 skipped · 1 selected');
    expect(lists[0].textContent).toContain('Removed from library');
    expect(lists[1].textContent).toContain('Skipped 5 times of 6 suggestions');
    expect(lists[2].textContent).toContain('Selected 1 time of 1 suggestion');
  });

  it('shows a dash for rates without data and empty list messages', () => {
    history();
    request().flush(stats({ skipRate: null, averageAttemptsPerDecision: null, firstPickRate: null, mostSkipped: [], mostSelected: [] }));
    fixture.detectChanges();
    const values = [...el().querySelectorAll('.picker-stats__value')].map(v => v.textContent?.trim());
    expect(values.slice(2)).toEqual(['—', '—', '—']);
    expect(el().textContent).toContain('Nothing skipped yet.');
    expect(el().textContent).toContain('Nothing selected yet.');
  });

  it('shows a retryable error and redirects on 401', async () => {
    history();
    request().flush(null, { status: 503, statusText: 'Down' });
    fixture.detectChanges();
    expect(el().textContent).toContain('Unable to load Picker history and stats');
    const retry = [...el().querySelectorAll('button')].find(b => b.textContent?.trim() === 'Try again')!;
    retry.click();
    history();
    request().flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();
    expect(TestBed.inject(AuthService).isAuthenticated()).toBe(false);
    expect(TestBed.inject(Router).url).toBe('/login');
  });
});
