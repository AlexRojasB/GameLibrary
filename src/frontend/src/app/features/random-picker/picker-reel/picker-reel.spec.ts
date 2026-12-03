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

describe('PickerReel round track', () => {
  const cover = (key: string): ReelCover => ({ key, name: key.toUpperCase(), coverImageUrl: null, coverUploadId: null });

  function create(items: ReelCover[]) {
    TestBed.configureTestingModule({ imports: [PickerReel], providers: [
      provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      { provide: SUPABASE_CLIENT, useValue: createMockSupabase(createTestSession()).client },
    ] });
    const fixture = TestBed.createComponent(PickerReel);
    fixture.componentRef.setInput('items', items);
    fixture.detectChanges();
    return fixture;
  }
  const hosts = (fixture: { nativeElement: HTMLElement }) =>
    [...fixture.nativeElement.querySelectorAll('app-cover-image')] as HTMLElement[];
  const frameX = (fixture: { nativeElement: HTMLElement }) =>
    (fixture.nativeElement.querySelector('.picker-track__frame') as HTMLElement).style.transform;

  afterEach(() => vi.useRealTimers());

  it('keeps the round in order, oldest on the left, with the frame on the current game', () => {
    const fixture = create([cover('a'), cover('b'), cover('c')]);
    expect(hosts(fixture)).toHaveLength(3);
    expect(hosts(fixture).map((host) => host.classList.contains('is-past'))).toEqual([true, true, false]);
    expect(frameX(fixture)).toBe('translateX(160px)');
  });

  it('opens a slot to the right, flips covers, then lands on the result and moves the frame onto it', () => {
    vi.useFakeTimers();
    const fixture = create([cover('a'), cover('b')]);
    let landed = false;
    fixture.componentInstance.landed.subscribe(() => (landed = true));
    fixture.componentRef.setInput('spin', { pool: ['a', 'b', 'c', 'd', 'e'].map(cover), result: cover('e') });
    fixture.detectChanges();

    const slot = () => fixture.nativeElement.querySelector('.picker-track__slot') as HTMLElement | null;
    expect(slot()).not.toBeNull();
    expect(hosts(fixture)).toHaveLength(3);
    expect(frameX(fixture)).toBe('translateX(80px)');
    // Games already shown never flash through the new slot.
    expect(['C', 'D', 'E'].some((name) => slot()!.textContent?.includes(name))).toBe(true);

    vi.advanceTimersByTime(1300);
    fixture.detectChanges();
    expect(slot()!.textContent).toContain('E');
    expect(slot()!.classList).toContain('is-landed');
    expect(frameX(fixture)).toBe('translateX(160px)');
    expect(landed).toBe(false);

    vi.advanceTimersByTime(700);
    expect(landed).toBe(true);
  });
});
