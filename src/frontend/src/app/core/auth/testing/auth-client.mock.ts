import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';

import { ActiveSession, AuthClient, AuthSession } from '../auth-client';
import { AuthService, SESSION_STORAGE_KEY } from '../auth.service';

export function createTestSession(overrides: Partial<ActiveSession> = {}): ActiveSession {
  return {
    id: 'session-1',
    user: { id: 'user-1', email: 'user@example.com' },
    access_token: 'test-access-token',
    expires_at: Math.floor(Date.now() / 1000) + 900,
    ...overrides,
  };
}

/** `emit` applies a session as if the service had just answered with it. */
export function createMockAuthClient(initialSession: ActiveSession | null = null) {
  // Each mock starts a new visit: drop the account a previous test left on the device.
  localStorage.removeItem(SESSION_STORAGE_KEY);
  sessionStorage.removeItem(SESSION_STORAGE_KEY);
  const auth = {
    getSession: vi.fn<AuthClient['getSession']>(async () => initialSession),
    signIn: vi.fn<AuthClient['signIn']>(async () => undefined),
    signUp: vi.fn<AuthClient['signUp']>(async () => undefined),
    signOut: vi.fn<AuthClient['signOut']>(async () => undefined),
    changePassword: vi.fn<AuthClient['changePassword']>(async () => undefined),
    requestPasswordReset: vi.fn<AuthClient['requestPasswordReset']>(async () => undefined),
    resetPassword: vi.fn<AuthClient['resetPassword']>(async () => undefined),
  };
  return {
    client: auth as unknown as AuthClient,
    auth,
    emit: (session: ActiveSession | null) => TestBed.inject(AuthService)['setSession'](session),
  };
}

/** What `AuthService.session()` exposes: the account, without its token. */
export function accountOf({ id, user }: ActiveSession): AuthSession {
  return { id, user };
}
