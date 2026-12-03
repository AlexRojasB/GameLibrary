import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { AuthService } from '../../../core/auth/auth.service';
import { SUPABASE_CLIENT } from '../../../core/auth/supabase-client';
import { createMockSupabase, createTestSession } from '../../../core/auth/testing/supabase-client.mock';
import { PickerHistoryRound, PickerHistorySuggestion } from '../random-picker';
import { PickerHistoryPage } from './picker-history-page';

@Component({ template: '' })
class DestinationStub {}

function suggestion(attempt: number, patch: Partial<PickerHistorySuggestion> = {}): PickerHistorySuggestion {
  return {
    attempt, libraryEntryId: `entry-${attempt}`, gameId: `game-${attempt}`, gameType: 'BoardGame',
    name: `Game ${attempt}`, coverImageUrl: null, coverUploadId: null, removed: false,
    suggestedAt: '2026-12-02T20:00:00Z', resolvedAt: '2026-12-02T20:01:00Z', disposition: 'Skipped', ...patch,
  };
}
function round(id: string, patch: Partial<PickerHistoryRound> = {}): PickerHistoryRound {
  return {
    id, mode: 'BoardGames', startedAt: '2026-12-02T20:00:00Z', endedAt: '2026-12-02T20:05:00Z',
    outcome: 'Selected', suggestions: [suggestion(1), suggestion(2, { disposition: 'Selected', name: 'Pandemic' })], ...patch,
  };
}

describe('PickerHistoryPage', () => {
  let fixture: ComponentFixture<PickerHistoryPage>;
  let http: HttpTestingController;

  beforeEach(async () => {
    const mock = createMockSupabase(createTestSession());
    TestBed.configureTestingModule({
      imports: [PickerHistoryPage],
      providers: [provideHttpClient(), provideHttpClientTesting(),
        provideRouter(['login', 'random-picker'].map(path => ({ path, component: DestinationStub }))),
        { provide: SUPABASE_CLIENT, useValue: mock.client }],
    });
    await TestBed.inject(AuthService).initialize();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PickerHistoryPage);
    fixture.detectChanges();
  });
  afterEach(() => http.verify());

  function text() { return (fixture.nativeElement as HTMLElement).textContent ?? ''; }
  function first() { return http.expectOne(r => r.url.endsWith('/random-picker/history')); }

  it('shows an empty state when there are no rounds', () => {
    first().flush({ rounds: [], nextCursor: null });
    fixture.detectChanges();
    expect(text()).toContain('No rounds yet');
    expect(text()).not.toContain('Load more');
  });

  it('renders rounds with outcome, mode, attempts and per-suggestion dispositions', () => {
    first().flush({
      rounds: [
        round('r2', { outcome: null, endedAt: null, mode: 'All',
          suggestions: [suggestion(1, { disposition: 'Pending', resolvedAt: null, removed: true, name: 'Gone' })] }),
        round('r1'),
        round('r0', { outcome: 'StartedOver', suggestions: [suggestion(1, { disposition: 'Dismissed' })] }),
      ],
      nextCursor: null,
    });
    fixture.detectChanges();
    const rounds = (fixture.nativeElement as HTMLElement).querySelectorAll('.picker-history__round');
    expect(rounds).toHaveLength(3);
    expect(rounds[0].textContent).toContain('In progress');
    expect(rounds[0].textContent).toContain('Current proposal');
    expect(rounds[0].textContent).toContain('Removed from library');
    expect(rounds[1].textContent).toContain('Selected Pandemic');
    expect(rounds[1].textContent).toContain('Board games');
    expect(rounds[1].textContent).toContain('2 suggestions');
    expect(rounds[1].textContent).toContain('Skipped');
    expect(rounds[2].textContent).toContain('Started over');
    expect(rounds[2].textContent).toContain('Cleared');
  });

  it('pages with the server cursor and appends', () => {
    first().flush({ rounds: [round('r1')], nextCursor: '123_abc' });
    fixture.detectChanges();
    const more = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find(b => b.textContent?.trim() === 'Load more')!;
    more.click();
    const next = http.expectOne(r => r.url.endsWith('/random-picker/history?cursor=123_abc'));
    next.flush({ rounds: [round('r0')], nextCursor: null });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('.picker-history__round')).toHaveLength(2);
    expect(text()).not.toContain('Load more');
  });

  it('shows a retryable error and redirects on 401', async () => {
    first().flush(null, { status: 503, statusText: 'Down' });
    fixture.detectChanges();
    expect(text()).toContain('Unable to load Picker history');
    const retry = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find(b => b.textContent?.trim() === 'Try again')!;
    retry.click();
    first().flush(null, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();
    expect(TestBed.inject(AuthService).isAuthenticated()).toBe(false);
    expect(TestBed.inject(Router).url).toBe('/login');
  });
});
