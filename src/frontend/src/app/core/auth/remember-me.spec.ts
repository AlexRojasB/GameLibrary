import { TestBed } from '@angular/core/testing';

import { AuthService } from './auth.service';
import { getRememberedEmail, setRememberedEmail } from './remembered-account';
import { isSessionRemembered, rememberAwareStorage, SESSION_PERSISTENCE_KEY, setSessionRemembered, SUPABASE_CLIENT } from './supabase-client';
import { createMockSupabase, createTestSession } from './testing/supabase-client.mock';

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

  it('stores the preference before the SDK persists the signed-in session', async () => {
    const mock = createMockSupabase();
    const seen: boolean[] = [];
    mock.auth.signInWithPassword.mockImplementation(async () => {
      seen.push(isSessionRemembered());
      return { data: { session: createTestSession(), user: createTestSession().user }, error: null };
    });
    TestBed.configureTestingModule({ providers: [{ provide: SUPABASE_CLIENT, useValue: mock.client }] });
    const auth = TestBed.inject(AuthService);
    await auth.initialize();

    await auth.signIn('user@example.com', 'password', false);
    await auth.signIn('user@example.com', 'password');

    expect(seen).toEqual([false, true]);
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
  function setup() {
    const session = createTestSession();
    const mock = createMockSupabase(session);
    TestBed.configureTestingModule({ providers: [{ provide: SUPABASE_CLIENT, useValue: mock.client }] });
    return { mock, auth: TestBed.inject(AuthService), session };
  }

  it('verifies the current password for the same account, updates it and signs out other sessions', async () => {
    const { mock, auth, session } = setup();
    await auth.initialize();
    mock.auth.signInWithPassword.mockResolvedValue({ data: { session, user: session.user }, error: null });
    mock.auth.updateUser.mockResolvedValue({ data: { user: session.user }, error: null });
    mock.auth.signOut.mockResolvedValue({ error: null });

    await expect(auth.changePassword('old-secret', 'new-secret')).resolves.toEqual({ otherSessionsSignedOut: true });

    expect(mock.auth.signInWithPassword).toHaveBeenCalledWith({ email: 'user@example.com', password: 'old-secret' });
    expect(mock.auth.updateUser).toHaveBeenCalledWith({ password: 'new-secret', current_password: 'old-secret' });
    expect(mock.auth.signOut).toHaveBeenCalledWith({ scope: 'others' });
    expect(auth.isAuthenticated()).toBe(true);
  });

  it('rejects a wrong current password without updating', async () => {
    const { mock, auth } = setup();
    await auth.initialize();
    mock.auth.signInWithPassword.mockResolvedValue({ data: { session: null, user: null }, error: { message: 'Invalid login credentials' } });

    await expect(auth.changePassword('wrong', 'new-secret')).rejects.toThrow('Current password is incorrect.');
    expect(mock.auth.updateUser).not.toHaveBeenCalled();
  });

  it('never updates when re-authentication returns another account', async () => {
    const { mock, auth } = setup();
    await auth.initialize();
    const other = createTestSession({ user: { ...createTestSession().user, id: 'user-2' } });
    mock.auth.signInWithPassword.mockResolvedValue({ data: { session: other, user: other.user }, error: null });

    await expect(auth.changePassword('old-secret', 'new-secret')).rejects.toThrow();
    expect(mock.auth.updateUser).not.toHaveBeenCalled();
  });

  it('maps provider update errors to safe messages', async () => {
    const { mock, auth, session } = setup();
    await auth.initialize();
    mock.auth.signInWithPassword.mockResolvedValue({ data: { session, user: session.user }, error: null });
    mock.auth.updateUser.mockResolvedValue({ data: { user: null }, error: { message: 'New password should be different from the old password.' } });

    await expect(auth.changePassword('same-secret', 'same-secret')).rejects.toThrow('New password must be different from your current password.');
    expect(mock.auth.signOut).not.toHaveBeenCalled();
  });

  it('reports a password change even when signing out other sessions fails', async () => {
    const { mock, auth, session } = setup();
    await auth.initialize();
    mock.auth.signInWithPassword.mockResolvedValue({ data: { session, user: session.user }, error: null });
    mock.auth.updateUser.mockResolvedValue({ data: { user: session.user }, error: null });
    mock.auth.signOut.mockRejectedValue(new Error('network'));

    await expect(auth.changePassword('old-secret', 'new-secret')).resolves.toEqual({ otherSessionsSignedOut: false });
  });

  it('requires a signed-in session', async () => {
    const mock = createMockSupabase(null);
    TestBed.configureTestingModule({ providers: [{ provide: SUPABASE_CLIENT, useValue: mock.client }] });
    const auth = TestBed.inject(AuthService);
    await auth.initialize();

    await expect(auth.changePassword('a', 'bbbbbb')).rejects.toThrow('Your session has expired. Sign in again.');
    expect(mock.auth.signInWithPassword).not.toHaveBeenCalled();
  });
});
