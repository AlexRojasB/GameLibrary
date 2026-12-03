import { reelMotionAllowed } from './picker-reel';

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
