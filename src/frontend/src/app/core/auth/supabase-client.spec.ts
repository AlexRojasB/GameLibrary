import { TestBed } from '@angular/core/testing';
import type { SupabaseClient } from '@supabase/supabase-js';

import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';
import { rejectRecoveryCallback } from './auth-startup';
import { createSupabaseClient, SUPABASE_CLIENT } from './supabase-client';
import { createTestSession } from './testing/supabase-client.mock';

const storageKey = 'sb-localhost-auth-token';
const implicit = (type: string) => new URLSearchParams({
  access_token: 'synthetic-callback-access', refresh_token: 'synthetic-callback-refresh',
  expires_in: '3600', token_type: 'bearer', ...(type ? { type } : {}),
}).toString();

describe('normal SDK factory / recovery exclusion (actual auth-js)', () => {
  let clients: SupabaseClient[];
  let fetchMock: ReturnType<typeof vi.fn>;
  const originalEnvironment = { ...environment };

  beforeEach(() => {
    clients = [];
    Object.assign(environment, { supabaseUrl: 'http://localhost:54321', supabaseKey: 'synthetic-public-key' });
    localStorage.clear();
    window.history.replaceState(null, '', '/');
    // A missed boundary can never contact a provider from this suite.
    fetchMock = vi.fn(async () => { throw new Error('Unexpected synthetic Auth request'); });
    vi.stubGlobal('fetch', fetchMock);
  });
  afterEach(async () => {
    TestBed.resetTestingModule();
    for (const client of clients) await client.auth.dispose();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    Object.assign(environment, originalEnvironment);
    localStorage.clear();
    window.history.replaceState(null, '', '/');
  });

  function client(): SupabaseClient {
    const value = createSupabaseClient();
    clients.push(value);
    return value;
  }

  it.each([
    '/reset-password?code=synthetic', '/%72eset-password;extra=value#' + implicit('signup'),
    '/#' + implicit('recovery'), '/login#' + implicit('recovery'),
    '/library?type=signup#' + implicit('recovery'), '/login?code=synthetic',
    '/login?token_hash=synthetic&type=recovery', '/login#error_description=synthetic-private',
  ])('rejects before constructor consumption while preserving the ordinary session: %s', async path => {
    const normal = createTestSession();
    const saved = JSON.stringify(normal);
    localStorage.setItem(storageKey, saved);
    localStorage.setItem(storageKey + '-code-verifier', 'synthetic-stale-verifier/recovery');
    localStorage.setItem('game-library-password-recovery', 'synthetic-old-isolated-state');
    window.history.replaceState(null, '', path);
    const set = vi.spyOn(Storage.prototype, 'setItem');
    const remove = vi.spyOn(Storage.prototype, 'removeItem');
    const sdk = client();
    expect(window.location.pathname + window.location.search + window.location.hash).toBe('/login');
    TestBed.configureTestingModule({ providers: [{ provide: SUPABASE_CLIENT, useValue: sdk }] });
    const auth = TestBed.inject(AuthService);
    const events: string[] = [];
    const { data } = sdk.auth.onAuthStateChange(event => { events.push(event); });
    await auth.initialize();
    expect(auth.session()).toEqual(normal);
    expect(localStorage.getItem(storageKey)).toBe(saved);
    expect(localStorage.getItem(storageKey + '-code-verifier')).toBe('synthetic-stale-verifier/recovery');
    expect(localStorage.getItem('game-library-password-recovery')).toBe('synthetic-old-isolated-state');
    expect(set.mock.calls.filter(([key]) => key === storageKey)).toEqual([]);
    expect(remove.mock.calls.filter(([key]) => key === storageKey || key === storageKey + '-code-verifier')).toEqual([]);
    expect(events).not.toContain('PASSWORD_RECOVERY');
    expect(events).not.toContain('SIGNED_OUT');
    expect(fetchMock).not.toHaveBeenCalled(); // No exchange, user lookup, logout or update.
    data.subscription.unsubscribe();
  });

  it('stays signed out on direct entry and on repeated main/factory cleanup', async () => {
    window.history.replaceState(null, '', '/?code=synthetic#' + implicit('recovery'));
    expect(rejectRecoveryCallback()).toBe(true); // main.ts boundary.
    const sdk = client(); // Rechecks the now-clean URL, with ordinary detection preserved.
    expect((await sdk.auth.getSession()).data.session).toBeNull();
    expect(localStorage.getItem(storageKey)).toBeNull();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it('does not construct any SDK client if scrubbing fails', () => {
    window.history.replaceState(null, '', '/reset-password?code=synthetic-private');
    vi.spyOn(window.history, 'replaceState').mockImplementation(() => { throw new Error(window.location.href); });
    expect(() => createSupabaseClient()).toThrow('Unable to safely discard the authentication callback.');
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each(['signup', 'magiclink', 'invite', 'email_change', ''])('preserves a successful ordinary implicit callback: %s', async type => {
    const user = createTestSession().user;
    fetchMock.mockImplementation(async (input: string, options: RequestInit) => {
      expect(new URL(input).pathname).toBe('/auth/v1/user');
      expect(options.method).toBe('GET');
      return new Response(JSON.stringify(user), { status: 200, headers: { 'Content-Type': 'application/json' } });
    });
    window.history.replaceState(null, '', '/login#' + implicit(type));
    const sdk = client();
    const { data, error } = await sdk.auth.getSession();
    expect(error).toBeNull();
    expect(data.session?.access_token).toBe('synthetic-callback-access');
    expect(data.session?.user.id).toBe(user.id);
    expect(JSON.parse(localStorage.getItem(storageKey)!)).toMatchObject({ access_token: 'synthetic-callback-access' });
    expect(window.location.hash).toBe('');
    expect(fetchMock).toHaveBeenCalledOnce();
  });

  it('restores a normal session after rejection and still permits explicit password sign-in', async () => {
    const normal = createTestSession();
    localStorage.setItem(storageKey, JSON.stringify(normal));
    window.history.replaceState(null, '', '/reset-password#' + implicit('recovery'));
    const sdk = client();
    TestBed.configureTestingModule({ providers: [{ provide: SUPABASE_CLIENT, useValue: sdk }] });
    const auth = TestBed.inject(AuthService);
    await auth.initialize();
    expect(auth.session()).toEqual(normal);
    fetchMock.mockImplementation(async (input: string, options: RequestInit) => {
      expect(new URL(input).pathname).toBe('/auth/v1/token');
      expect(new URL(input).searchParams.get('grant_type')).toBe('password');
      expect(JSON.parse(options.body as string)).toMatchObject({ email: 'synthetic@example.test', password: 'synthetic-password' });
      return new Response(JSON.stringify({ ...normal, access_token: 'synthetic-new-sign-in' }), {
        status: 200, headers: { 'Content-Type': 'application/json' },
      });
    });
    await auth.signIn('synthetic@example.test', 'synthetic-password');
    expect(auth.accessToken()).toBe('synthetic-new-sign-in');
    expect(fetchMock).toHaveBeenCalledOnce();
  });
});
