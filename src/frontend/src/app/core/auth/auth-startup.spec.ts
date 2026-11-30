import { rejectRecoveryCallback } from './auth-startup';

describe('release authentication startup boundary', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    window.history.replaceState(null, '', '/');
  });

  it.each([
    '/forgot-password', '/forgot-password?next=https://untrusted.test',
    '/reset-password', '/reset-password?code=synthetic',
    '/reset-password/', '/%72eset-password', '/reset-password;extra=value',
    '/%72eset-password/child', '/reset-password%2Fchild', '/%E0%A4%A',
    '/?code=synthetic', '/login#code=synthetic', '/library?token_hash=synthetic',
    '/?token=synthetic', '/login?type=recovery', '/health#type=recovery',
    '/login?type=signup#type=recovery&access_token=synthetic',
    '/login?type=recovery&type=signup', '/login#type=signup&type=recovery',
    '/login?type=%52ECOVERY', '/login?type=+recovery+',
    '/?error=denied&error_description=synthetic-private-value',
    '/login#error_code=otp_expired',
  ])('discards the entire rejected envelope on %s without storage access', path => {
    window.history.replaceState({ privateNavigation: 'synthetic' }, '', path);
    const set = vi.spyOn(Storage.prototype, 'setItem');
    const remove = vi.spyOn(Storage.prototype, 'removeItem');
    const clear = vi.spyOn(Storage.prototype, 'clear');
    expect(rejectRecoveryCallback()).toBe(true);
    expect(window.location.pathname + window.location.search + window.location.hash).toBe('/login');
    expect(window.history.state).toBeNull();
    expect(rejectRecoveryCallback()).toBe(false); // Idempotent, no credential handoff.
    expect(set).not.toHaveBeenCalled();
    expect(remove).not.toHaveBeenCalled();
    expect(clear).not.toHaveBeenCalled();
  });

  it.each([
    '/', '/login', '/register', '/library?search=board',
    '/login#access_token=synthetic&refresh_token=synthetic&type=signup',
    '/#access_token=synthetic&refresh_token=synthetic&type=magiclink',
    '/login#access_token=synthetic&refresh_token=synthetic&provider_token=synthetic',
  ])('leaves supported ordinary navigation/implicit callbacks unchanged: %s', path => {
    window.history.replaceState({ normal: true }, '', path);
    const before = window.location.href;
    expect(rejectRecoveryCallback()).toBe(false);
    expect(window.location.href).toBe(before);
    expect(window.history.state).toEqual({ normal: true });
  });

  it('fails closed with a constant error if URL scrubbing fails', () => {
    window.history.replaceState(null, '', '/reset-password?code=synthetic-private-value');
    vi.spyOn(window.history, 'replaceState').mockImplementation(() => { throw new Error(window.location.href); });
    expect(() => rejectRecoveryCallback()).toThrow('Unable to safely discard the authentication callback. Open Sign in again.');
    try { rejectRecoveryCallback(); } catch (error) {
      expect(String(error)).not.toContain('synthetic-private-value');
      expect((error as Error).cause).toBeUndefined();
    }
  });
});
