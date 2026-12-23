import { TestBed } from '@angular/core/testing';

import { ActiveSession, AUTH_CLIENT, AuthRequestError } from './auth-client';
import { AuthService, SESSION_STORAGE_KEY } from './auth.service';
import { accountOf, createMockAuthClient, createTestSession } from './testing/auth-client.mock';

function setup(initial: ActiveSession | null = null, known?: object) {
  const mock = createMockAuthClient(initial);
  if (known) localStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(known));
  TestBed.configureTestingModule({ providers: [{ provide: AUTH_CLIENT, useValue: mock.client }] });
  return { mock, auth: TestBed.inject(AuthService) };
}

const expired = () => createTestSession({ access_token: 'expired-token', expires_at: Math.floor(Date.now() / 1000) - 1 });

describe('AuthService', () => {
  it('restores the session from the cookie when this device knows no account', async () => {
    const { auth } = setup(createTestSession());
    await auth.initialize();
    expect(auth.isAuthenticated()).toBe(true);
    expect(auth.accessToken()).toBe('test-access-token');
  });

  it.each([null, 'unreachable'])('stays signed out without a session (%s)', async (failure) => {
    const { mock, auth } = setup(null);
    if (failure) mock.auth.getSession.mockRejectedValue(new AuthRequestError(0));
    await auth.initialize();
    expect(auth.isAuthenticated()).toBe(false);
    expect(auth.accessToken()).toBeNull();
    expect(auth.apiToken()).toBeNull();
  });

  it('opens with the known account without waiting for the service, then renews on first use', async () => {
    const session = createTestSession();
    const { mock, auth } = setup(session, accountOf(session));
    await auth.initialize();
    expect(auth.session()).toEqual(accountOf(session));
    expect(mock.auth.getSession).not.toHaveBeenCalled();
    await expect(auth.apiToken()).resolves.toBe('test-access-token');
  });

  it('keeps the known account when the first renewal cannot reach the service', async () => {
    const { mock, auth } = setup(null, accountOf(createTestSession()));
    mock.auth.getSession.mockRejectedValue(new AuthRequestError(0));
    await auth.initialize();
    await expect(auth.apiToken()).rejects.toThrow();
    expect(auth.isAuthenticated()).toBe(true);
  });

  it('signs out a known account whose session ended', async () => {
    const { auth } = setup(null, accountOf(createTestSession()));
    await auth.initialize();
    await expect(auth.apiToken()).resolves.toBeNull();
    expect(auth.isAuthenticated()).toBe(false);
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();
  });

  it.each(['{broken', '"text"', '{"id":"a"}', '{"id":"a","user":{"id":1}}'])('ignores an unusable stored account: %s', async (stored) => {
    const mock = createMockAuthClient();
    localStorage.setItem(SESSION_STORAGE_KEY, stored);
    TestBed.configureTestingModule({ providers: [{ provide: AUTH_CLIENT, useValue: mock.client }] });
    const auth = TestBed.inject(AuthService);
    await auth.initialize();
    expect(auth.isAuthenticated()).toBe(false);
  });

  it('signs in, and stores the account but never the token', async () => {
    const { mock, auth } = setup();
    await auth.initialize();
    mock.auth.getSession.mockResolvedValue(createTestSession());

    await auth.signIn('user@example.com', 'password');

    expect(mock.auth.signIn).toHaveBeenCalledExactlyOnceWith('user@example.com', 'password', true);
    expect(auth.isAuthenticated()).toBe(true);
    expect(auth.accessToken()).toBe('test-access-token');
    expect(JSON.parse(localStorage.getItem(SESSION_STORAGE_KEY)!)).toEqual(accountOf(createTestSession()));
    expect(JSON.stringify({ ...localStorage })).not.toContain('test-access-token');
  });

  it('reports a sign-in whose cookie the browser discarded', async () => {
    const { auth } = setup();
    await auth.initialize();
    await expect(auth.signIn('user@example.com', 'password')).rejects.toThrow('Unable to complete that action.');
    expect(auth.isAuthenticated()).toBe(false);
  });

  it.each([
    [401, 'INVALID_EMAIL_OR_PASSWORD', 'Invalid email or password.'],
    [429, '', 'Too many attempts.'],
    [0, 'UNREACHABLE', 'Unable to reach the authentication service.'],
    [502, '', 'Unable to reach the authentication service.'],
    [400, 'PRIVATE_PROVIDER_DETAIL', 'Unable to complete that action.'],
  ])('shows a safe message for sign-in failure %s %s', async (status, code, message) => {
    const { mock, auth } = setup();
    await auth.initialize();
    mock.auth.signIn.mockRejectedValue(new AuthRequestError(status, code));
    await expect(auth.signIn('user@example.com', 'wrong')).rejects.toThrow(message);
    expect(auth.isAuthenticated()).toBe(false);
  });

  it('signs up and reports whether the session is immediately usable', async () => {
    const { mock, auth } = setup();
    await auth.initialize();
    await expect(auth.signUp('new@example.com', 'password')).resolves.toEqual({ needsEmailConfirmation: true });
    expect(auth.isAuthenticated()).toBe(false);
    mock.auth.getSession.mockResolvedValue(createTestSession());
    await expect(auth.signUp('new@example.com', 'password')).resolves.toEqual({ needsEmailConfirmation: false });
    expect(auth.isAuthenticated()).toBe(true);
  });

  it.each([
    ['USER_ALREADY_EXISTS_USE_ANOTHER_EMAIL', 'An account with this email already exists.'],
    ['EMAIL_PASSWORD_SIGN_UP_DISABLED', 'New accounts are not available.'],
    ['PASSWORD_TOO_SHORT', 'Password must be at least 8 characters.'],
  ])('shows a safe message for sign-up failure %s', async (code, message) => {
    const { mock, auth } = setup();
    await auth.initialize();
    mock.auth.signUp.mockRejectedValue(new AuthRequestError(400, code));
    await expect(auth.signUp('taken@example.com', 'password')).rejects.toThrow(message);
  });

  it('signs out and forgets the account on this device', async () => {
    const { auth } = setup(createTestSession());
    await auth.initialize();
    await auth.signOut();
    expect(auth.isAuthenticated()).toBe(false);
    expect(auth.accessToken()).toBeNull();
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();
  });

  it('stays signed in when the service did not confirm the sign-out', async () => {
    const { mock, auth } = setup(createTestSession());
    await auth.initialize();
    mock.auth.signOut.mockRejectedValue(new AuthRequestError(0));
    await expect(auth.signOut()).rejects.toThrow('Unable to reach');
    expect(auth.isAuthenticated()).toBe(true);
  });

  it('shares one renewal between concurrent requests and keeps the session snapshot', async () => {
    const { mock, auth } = setup(expired());
    await auth.initialize();
    const snapshot = auth.session();
    mock.auth.getSession.mockClear();
    mock.auth.getSession.mockResolvedValue(createTestSession({ access_token: 'renewed-token' }));
    await expect(Promise.all([auth.apiToken(), auth.apiToken()])).resolves.toEqual(['renewed-token', 'renewed-token']);
    expect(mock.auth.getSession).toHaveBeenCalledTimes(1);
    expect(auth.session()).toBe(snapshot);
    expect(auth.apiToken()).toBe('renewed-token');
  });

  it('uses a token that is still valid when an early renewal fails', async () => {
    const { mock, auth } = setup(createTestSession({ expires_at: Math.floor(Date.now() / 1000) + 30 }));
    await auth.initialize();
    mock.auth.getSession.mockRejectedValue(new AuthRequestError(0));
    await expect(auth.apiToken()).resolves.toBe('test-access-token');
  });

  it('never sends a request of one account with the token of another', async () => {
    const { mock, auth } = setup(expired());
    await auth.initialize();
    mock.auth.getSession.mockResolvedValue(createTestSession({ user: { id: 'other', email: 'other@example.com' } }));
    await expect(auth.apiToken()).rejects.toThrow('Another account signed in.');
    expect(auth.session()?.user.id).toBe('other');
  });

  it('does not restore an older answer after signing out during a renewal', async () => {
    const { mock, auth } = setup(expired());
    await auth.initialize();
    let resolve!: (value: ActiveSession) => void;
    mock.auth.getSession.mockReturnValue(new Promise((done) => { resolve = done; }));
    const pending = auth.apiToken();
    auth.clearLocalSession();
    resolve(createTestSession());
    await expect(pending).resolves.toBeNull();
    expect(auth.session()).toBeNull();
  });

  it('follows a sign-out in another tab', async () => {
    const { mock, auth } = setup(createTestSession());
    await auth.initialize();
    mock.auth.getSession.mockResolvedValue(null);
    window.dispatchEvent(new StorageEvent('storage', { key: 'unrelated' }));
    window.dispatchEvent(new StorageEvent('storage', { key: SESSION_STORAGE_KEY }));
    await vi.waitFor(() => expect(auth.isAuthenticated()).toBe(false));
  });

  it('increments generation synchronously for U→W→U/logout but not same-subject token renewal', async () => {
    const { mock, auth } = setup(createTestSession());
    await auth.initialize();
    const changed = vi.fn(); const subscription = auth.subjectChanges.subscribe(changed);
    const initial = auth.generation();
    mock.emit(createTestSession({ access_token: 'new-token' }));
    expect(auth.generation()).toBe(initial); expect(changed).not.toHaveBeenCalled();
    mock.emit(createTestSession({ user: { ...createTestSession().user, id: 'other' } }));
    mock.emit(createTestSession());
    expect(auth.generation()).toBe(initial + 2); expect(changed).toHaveBeenCalledTimes(2);
    auth.clearLocalSession(); expect(auth.generation()).toBe(initial + 3); expect(changed).toHaveBeenCalledTimes(3);
    subscription.unsubscribe();
  });
});
