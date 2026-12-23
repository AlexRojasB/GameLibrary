import { InjectionToken } from '@angular/core';

export interface AuthSession {
  id: string;
  user: { id: string; email: string };
}

/** A session together with the short-lived token the Game Library API accepts. */
export interface ActiveSession extends AuthSession {
  access_token: string;
  /** Seconds since the epoch, on this device's clock. */
  expires_at: number;
}

export class AuthRequestError extends Error {
  /** `status` is 0 when the service could not be reached. */
  constructor(readonly status: number, readonly code = '') {
    super(code || `Auth request failed (${status}).`);
  }
}

/**
 * Neon Auth (managed Better Auth) through the app's own origin, so its HttpOnly
 * session cookie is first-party. `api/auth.mjs` forwards these requests on Vercel
 * and `proxy.conf.mjs` does so for `ng serve`. The cookie is never readable here.
 */
export class AuthClient {
  async getSession(): Promise<ActiveSession | null> {
    const { body, headers } = await this.request('get-session');
    const accessToken = headers.get('set-auth-jwt');
    const { session, user } = (body ?? {}) as { session?: { id: string }; user?: { id: string; email: string } };
    if (!session || !user) return null;
    if (!accessToken) throw new AuthRequestError(502, 'MISSING_ACCESS_TOKEN');
    return {
      id: session.id,
      user: { id: user.id, email: user.email },
      access_token: accessToken,
      expires_at: Math.floor(Date.now() / 1000) + tokenLifetime(accessToken),
    };
  }

  async signIn(email: string, password: string, rememberMe: boolean): Promise<void> {
    await this.request('sign-in/email', { email, password, rememberMe });
  }

  async signUp(email: string, password: string): Promise<void> {
    // Neon requires a display name. The app never shows one.
    await this.request('sign-up/email', { email, password, name: email });
  }

  async signOut(): Promise<void> {
    await this.request('sign-out', {});
  }

  /** Neon verifies the current password and replaces every session with a new one for this device. */
  async changePassword(currentPassword: string, newPassword: string): Promise<void> {
    await this.request('change-password', { currentPassword, newPassword, revokeOtherSessions: true });
  }

  async requestPasswordReset(email: string, redirectTo: string): Promise<void> {
    await this.request('request-password-reset', { email, redirectTo });
  }

  async resetPassword(token: string, newPassword: string): Promise<void> {
    await this.request('reset-password', { token, newPassword });
  }

  private async request(path: string, body?: object): Promise<{ body: unknown; headers: Headers }> {
    let response: Response;
    let result: unknown;
    try {
      response = await fetch(`/api/auth/${path}`, {
        method: body ? 'POST' : 'GET',
        headers: body ? { 'Content-Type': 'application/json' } : {},
        body: body && JSON.stringify(body),
        credentials: 'same-origin',
        cache: 'no-store',
        signal: AbortSignal.timeout(15_000),
      });
      result = await response.json().catch((error: unknown) => {
        // An error page is not JSON; a dropped connection or timeout must still fail.
        if (error instanceof SyntaxError && !response.ok) return null;
        throw error;
      });
    } catch {
      throw new AuthRequestError(0, 'UNREACHABLE');
    }
    if (!response.ok) {
      const code = (result as { code?: unknown } | null)?.code;
      throw new AuthRequestError(response.status, typeof code === 'string' ? code : '');
    }
    return { body: result, headers: response.headers };
  }
}

/** Uses the token's own duration, not its absolute times, so a wrong device clock is harmless. */
function tokenLifetime(token: string): number {
  try {
    const encoded = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const { iat, exp } = JSON.parse(atob(encoded)) as { iat: number; exp: number };
    return Number.isFinite(exp - iat) ? exp - iat : 0;
  } catch {
    return 0;
  }
}

export const AUTH_CLIENT = new InjectionToken<AuthClient>('Auth client', {
  providedIn: 'root',
  factory: () => new AuthClient(),
});
