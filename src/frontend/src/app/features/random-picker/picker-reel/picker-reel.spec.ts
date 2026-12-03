import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { SUPABASE_CLIENT } from '../../../core/auth/supabase-client';
import { createMockSupabase, createTestSession } from '../../../core/auth/testing/supabase-client.mock';

import { PickerReel, ReelCover, reelMotionAllowed } from './picker-reel';

describe('reelMotionAllowed', () => {
  const original = window.matchMedia;
  afterEach(() => { window.matchMedia = original; });

  it('plays only when the user has not asked for reduced motion', () => {
    window.matchMedia = ((query: string) => ({ matches: query.includes('no-preference') })) as unknown as typeof window.matchMedia;
    expect(reelMotionAllowed()).toBe(true);
    window.matchMedia = (() => ({ matches: false })) as unknown as typeof window.matchMedia;
    expect(reelMotionAllowed()).toBe(false);
  });
});

describe('PickerReel semi-roulette', () => {
  const cover = (key: string): ReelCover => ({ key, name: key.toUpperCase(), coverImageUrl: null, coverUploadId: null });

  it('puts the games already shown on the left, the latest in the frame, and the new game last', async () => {
    TestBed.configureTestingModule({ imports: [PickerReel], providers: [
      provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      { provide: SUPABASE_CLIENT, useValue: createMockSupabase(createTestSession()).client },
    ] });
    const fixture = TestBed.createComponent(PickerReel);
    fixture.componentRef.setInput('pool', ['a', 'b', 'c', 'd', 'e'].map(cover));
    fixture.componentRef.setInput('trail', [cover('a'), cover('b')]);
    fixture.componentRef.setInput('result', cover('e'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const covers = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.picker-reel__cover')] as HTMLElement[];
    const names = covers.map((element) => element.textContent?.replace('No cover', '').trim());
    expect(names.slice(0, 2)).toEqual(['A', 'B']);
    expect(names.at(-1)).toBe('E');
    // Shown games never come back as candidates in the same round.
    expect(names.slice(2, -1).every((name) => name === 'C' || name === 'D')).toBe(true);
    expect(covers.slice(0, 2).every((element) => element.classList.contains('is-shown'))).toBe(true);
    expect(covers.at(-1)?.classList).toContain('is-result');
  });
});
