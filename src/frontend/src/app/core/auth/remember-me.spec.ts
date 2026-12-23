import { TestBed } from '@angular/core/testing';

import { AuthService, SESSION_STORAGE_KEY } from './auth.service';
import { getRememberedEmail, setRememberedEmail } from './remembered-account';
import { AUTH_CLIENT, AuthRequestError } from './auth-client';
import { isSessionRemembered, rememberAwareStorage, SESSION_PERSISTENCE_KEY, setSessionRemembered } from './session-storage';
import { createMockAuthClient, createTestSession } from './testing/auth-client.mock';

describe('GL-06 Remember me storage', () => {
  beforeEach(() => { localStorage.clear(); sessionStorage.clear(); });
  afterEach(() => { localStorage.clear(); sessionStorage.clear(); });

  it('remembers the session by default, keeping the previous persistent behavior', () => {
    expect(isSessionRemembered()).toBe(true);
    rememberAwareStorage.setItem('sb-token', 'session');
    expect(localStorage.getItem('sb-token')).toBe('session');
    expect(sessionStorage.getItem('sb-token')).toBeNull();
  });

  it('keeps a not-remembered session only in this tab and removes any persistent copy', () => {
    localStorage.setItem('sb-token', 'old-persistent');
    setSessionRemembered(false);
    rememberAwareStorage.setItem('sb-token', 'tab-only');
    expect(sessionStorage.getItem('sb-token')).toBe('tab-only');
    expect(localStorage.getItem('sb-token')).toBeNull();
    expect(rememberAwareStorage.getItem('sb-token')).toBe('tab-only');
    expect(localStorage.getItem(SESSION_PERSISTENCE_KEY)).toBe('false');
  });

  it('moves the session back to persistent storage when Remember me is checked again', () => {
    setSessionRemembered(false);
    rememberAwareStorage.setItem('sb-token', 'tab-only');
    setSessionRemembered(true);
    rememberAwareStorage.setItem('sb-token', 'persistent');
    expect(localStorage.getItem('sb-token')).toBe('persistent');
    expect(sessionStorage.getItem('sb-token')).toBeNull();
    expect(localStorage.getItem(SESSION_PERSISTENCE_KEY)).toBeNull();
  });

  it('removes the session from both stores', () => {
    localStorage.setItem('sb-token', 'a');
    sessionStorage.setItem('sb-token', 'b');
    rememberAwareStorage.removeItem('sb-token');
    expect(localStorage.getItem('sb-token')).toBeNull();
    expect(sessionStorage.getItem('sb-token')).toBeNull();
  });

  it('asks for a matching session lifetime and keeps the account in the chosen store', async () => {
    const mock = createMockAuthClient();
    TestBed.configureTestingModule({ providers: [{ provide: AUTH_CLIENT, useValue: mock.client }] });
    const auth = TestBed.inject(AuthService);
    await auth.initialize();
    mock.auth.getSession.mockResolvedValue(createTestSession());

    await auth.signIn('user@example.com', 'password', false);
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();
    expect(sessionStorage.getItem(SESSION_STORAGE_KEY)).toContain('session-1');
    await auth.signIn('user@example.com', 'password');
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toContain('session-1');
    expect(sessionStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();

    expect(mock.auth.signIn.mock.calls.map((call) => call[2])).toEqual([false, true]);
  });

  it('remembers the account email independently from the session', () => {
    setRememberedEmail(' user@example.com ');
    setSessionRemembered(false);
    expect(getRememberedEmail()).toBe('user@example.com');
    rememberAwareStorage.removeItem('sb-token');
    expect(getRememberedEmail()).toBe('user@example.com');
    setRememberedEmail(null);
    expect(getRememberedEmail()).toBe('');
  });
});

describe('GL-08 AuthService.changePassword', () => {
  async function setup(session: ReturnType<typeof createTestSession> | null = createTestSession()) {
    const mock = createMockAuthClient(session);
    TestBed.configureTestingModule({ providers: [{ provide: AUTH_CLIENT, useValue: mock.client }] });
    const auth = TestBed.inject(AuthService);
    await auth.initialize();
    return { mock, auth };
  }

  it('changes the password and adopts the replacement session', async () => {
    const { mock, auth } = await setup();
    mock.auth.getSession.mockResolvedValue(createTestSession({ id: 'session-2', access_token: 'new-token' }));
    await auth.changePassword('old-secret', 'new-secret');
    expect(mock.auth.changePassword).toHaveBeenCalledExactlyOnceWith('old-secret', 'new-secret');
    expect(auth.session()?.id).toBe('session-2');
    expect(auth.accessToken()).toBe('new-token');
  });

  it('reports success even when reading the replacement session fails', async () => {
    const { mock, auth } = await setup();
    mock.auth.getSession.mockRejectedValue(new AuthRequestError(0));
    await expect(auth.changePassword('old-secret', 'new-secret')).resolves.toBeUndefined();
    expect(auth.isAuthenticated()).toBe(true);
  });

  it.each([
    [400, 'INVALID_PASSWORD', 'Current password is incorrect.'],
    [400, 'PASSWORD_TOO_SHORT', 'Password must be at least 8 characters.'],
    [401, 'UNAUTHORIZED', 'Your session has expired. Sign in again.'],
    [400, 'PRIVATE_PROVIDER_DETAIL', 'Unable to complete that action. Please try again.'],
  ])('maps %s %s to a safe message', async (status, code, message) => {
    const { mock, auth } = await setup();
    mock.auth.changePassword.mockRejectedValue(new AuthRequestError(status, code));
    await expect(auth.changePassword('old-secret', 'new-secret')).rejects.toThrow(message);
  });

  it('requires a signed-in session', async () => {
    const { mock, auth } = await setup(null);
    await expect(auth.changePassword('a', 'bbbbbbbb')).rejects.toThrow('Your session has expired. Sign in again.');
    expect(mock.auth.changePassword).not.toHaveBeenCalled();
  });
});
