import type { AuthSession } from '../../../core/auth/auth-client';

// Presentation/lifetime identity only, never authorization. The session ID survives
// token renewals and a new login gets a new one.
export function coverSessionKey(session: AuthSession | null): string | null {
  return session && `${session.user.id}:${session.id}`;
}
