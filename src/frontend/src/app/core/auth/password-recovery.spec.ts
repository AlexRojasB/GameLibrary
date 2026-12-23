import { captureRecoveryToken, recoveryRedirect } from './password-recovery';

describe('password recovery callback boundary', () => {
  afterEach(() => window.history.replaceState(null, '', '/'));

  it('captures one token once and strips URL values before bootstrap', () => {
    window.history.replaceState(null, '', '/reset-password?token=synthetic-token');
    const take = captureRecoveryToken();
    expect(window.location.pathname + window.location.search + window.location.hash).toBe('/reset-password');
    expect(take()).toBe('synthetic-token');
    expect(take()).toBeNull();
  });

  it.each([
    '', '?token=', '?token=one&token=two', '?token=one&next=https://evil.test',
    '?type=recovery', '#access_token=synthetic&type=recovery',
    '?error=INVALID_TOKEN', '?code=one', '?error=denied&error_description=private-value', '#error=expired&error_description=private-value',
    '?token=one#type=recovery', '?token_hash=one&type=recovery',
  ])('fails closed and scrubs unsupported callbacks: %s', suffix => {
    window.history.replaceState(null, '', '/reset-password' + suffix);
    expect(captureRecoveryToken()()).toBeNull();
    expect(window.location.search + window.location.hash).toBe('');
  });

  it('does not consume or change non-recovery auth URLs', () => {
    window.history.replaceState(null, '', '/login#access_token=synthetic&type=signup');
    expect(captureRecoveryToken()()).toBeNull();
    expect(window.location.hash).toContain('type=signup');
  });

  it.each([
    '/reset-password/', '/%72eset-password', '/reset-password;extra=value', '/%72eset-password/',
  ])('rejects noncanonical recovery path %s and scrubs its URL credentials', path => {
    window.history.replaceState(null, '', path + '?token=synthetic-token#access_token=synthetic&type=recovery');
    expect(captureRecoveryToken()()).toBeNull();
    expect(window.location.pathname + window.location.search + window.location.hash).toBe('/reset-password');
  });

  it('uses only the current origin and the fixed callback, never query destinations', () => {
    window.history.replaceState(null, '', '/forgot-password?redirectTo=https://evil.test');
    expect(recoveryRedirect()).toBe(window.location.origin + '/reset-password');
  });
});
