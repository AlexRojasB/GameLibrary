import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Subject } from 'rxjs';

import { environment } from '../../../environments/environment';

import { ActiveSession, AUTH_CLIENT, AuthRequestError, AuthSession } from './auth-client';
import { rememberAwareStorage, setSessionRemembered } from './session-storage';

export class AuthServiceError extends Error {}

export interface SignUpResult {
  needsEmailConfirmation: boolean;
}

const e2eStorageKey = 'game-library-e2e-session';
/** Who is signed in on this device, never a credential. */
export const SESSION_STORAGE_KEY = 'game-library-session';
/** Renew an access token this many seconds before it expires. */
const renewalMargin = 60;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly client = inject(AUTH_CLIENT);

  private readonly authSession = signal<AuthSession | null>(null);
  private readonly token = signal<{ value: string; expiresAt: number } | null>(null);
  private renewal: Promise<string | null> | null = null;
  private initPromise: Promise<void> | null = null;
  private initialized = false;
  private sessionRevision = 0;
  private readonly identityVersion = signal(0);
  private readonly identityChanged = new Subject<void>();
  readonly generation = this.identityVersion.asReadonly();
  readonly subjectChanges = this.identityChanged.asObservable();

  readonly session = this.authSession.asReadonly();
  readonly isAuthenticated = computed(() => this.authSession() !== null);
  readonly accessToken = computed(() => this.token()?.value ?? null);

  constructor() {
    // Another tab signed in or out. sessionStorage never raises this event elsewhere.
    const listener = (event: StorageEvent) => {
      if (environment.e2e.enabled) {
        if (event.key === e2eStorageKey) this.setSession(readE2eSession());
      } else if (event.key === SESSION_STORAGE_KEY) {
        void this.renew().catch(() => undefined);
      }
    };
    window.addEventListener('storage', listener);
    inject(DestroyRef).onDestroy(() => window.removeEventListener('storage', listener));
    void this.initialize();
  }

  initialize(): Promise<void> {
    this.initPromise ??= this.doInitialize().finally(() => { this.initialized = true; });
    return this.initPromise;
  }

  /**
   * @param remember GL-06 Remember me: keep the session after the browser/PWA is
   * closed (default, previous behavior) or only for this tab.
   */
  async signIn(email: string, password: string, remember = true): Promise<void> {
    // Chosen before the session is stored so it lands in the right store.
    setSessionRemembered(remember);
    if (environment.e2e.enabled) {
      await this.signInE2e(email, password);
      return;
    }

    try {
      await this.client.signIn(email, password, remember);
      const session = await this.client.getSession();
      if (!session) throw new Error('The browser did not keep the session cookie.');
      this.setSession(session);
    } catch (error) {
      throw new AuthServiceError(authErrorMessage(error));
    }
  }

  async signUp(email: string, password: string): Promise<SignUpResult> {
    try {
      await this.client.signUp(email, password);
      const session = await this.client.getSession();
      this.setSession(session);
      return { needsEmailConfirmation: session === null };
    } catch (error) {
      throw new AuthServiceError(authErrorMessage(error));
    }
  }

  /**
   * Stays signed in when the service cannot confirm: only the service can remove the
   * session cookie, so reporting success would leave the account open on this device.
   */
  async signOut(): Promise<void> {
    if (!environment.e2e.enabled) {
      try {
        await this.client.signOut();
      } catch (error) {
        throw new AuthServiceError(authErrorMessage(error));
      }
    }
    this.clearLocalSession();
  }

  /**
   * GL-08 change password while signed in. The service verifies the current password
   * and signs out the user's other sessions. Already-issued access tokens elsewhere
   * expire within 15 minutes.
   */
  async changePassword(currentPassword: string, newPassword: string): Promise<void> {
    if (!this.authSession()) throw new AuthServiceError('Your session has expired. Sign in again.');
    if (environment.e2e.enabled) throw new AuthServiceError('Password change is not available in this environment.');

    try {
      await this.client.changePassword(currentPassword, newPassword);
    } catch (error) {
      if (error instanceof AuthRequestError && error.status === 401) {
        throw new AuthServiceError('Your session has expired. Sign in again.');
      }
      throw new AuthServiceError(authErrorMessage(error));
    }
    // The password did change; the next API request renews again if this fails.
    await this.renew().catch(() => undefined);
  }

  /**
   * Token for an API request: immediate while the current one is valid, otherwise a
   * renewal shared by concurrent requests. Null means signed out. Rejects when the
   * service is unreachable or another account signed in meanwhile.
   */
  apiToken(): string | null | Promise<string | null> {
    if (!this.authSession()) return null;
    const token = this.token();
    if (token && (environment.e2e.enabled || token.expiresAt - renewalMargin > nowInSeconds())) return token.value;
    return this.renew();
  }

  clearLocalSession(): void {
    this.setSession(null);
    if (environment.e2e.enabled) {
      rememberAwareStorage.removeItem(e2eStorageKey);
    }
  }

  private async doInitialize(): Promise<void> {
    if (environment.e2e.enabled) {
      this.setSession(readE2eSession());
      return;
    }

    // Open at once with the known account; its first API request renews the token and
    // finds out if the session ended. This also keeps the app open while offline.
    const known = readKnownSession();
    if (known) {
      this.setSession(known);
      return;
    }
    await this.renew().catch(() => undefined);
  }

  private renew(): Promise<string | null> {
    this.renewal ??= this.doRenew().finally(() => { this.renewal = null; });
    return this.renewal;
  }

  private async doRenew(): Promise<string | null> {
    const revision = this.sessionRevision;
    const user = this.authSession()?.user.id;
    try {
      const session = await this.client.getSession();
      // A sign-in or sign-out that finished meanwhile is newer than this answer.
      if (revision === this.sessionRevision) this.setSession(session);
    } catch (error) {
      const token = this.token();
      if (token && token.expiresAt > nowInSeconds()) return token.value;
      throw error;
    }
    const current = this.authSession()?.user.id;
    if (user && current && user !== current) throw new Error('Another account signed in.');
    return this.token()?.value ?? null;
  }

  private async signInE2e(email: string, password: string): Promise<void> {
    try {
      const response = await fetch(`${environment.apiBaseUrl}/e2e/auth/session`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email, password }),
      });
      if (!response.ok) {
        throw new AuthRequestError(response.status);
      }
      const body = (await response.json()) as E2eSessionResponse;
      const session = makeE2eSession(body);
      rememberAwareStorage.setItem(e2eStorageKey, JSON.stringify(session));
      this.setSession(session);
    } catch (error) {
      throw new AuthServiceError(authErrorMessage(error));
    }
  }

  private setSession(session: ActiveSession | AuthSession | null): void {
    this.sessionRevision++;
    const changed = (this.authSession()?.user.id ?? null) !== (session?.user.id ?? null);
    this.token.set(session && 'access_token' in session
      ? { value: session.access_token, expiresAt: session.expires_at } : null);
    // Renewing the token must not reset UI state bound to the same session.
    if (!sameSession(this.authSession(), session)) {
      this.authSession.set(session && { id: session.id, user: { id: session.user.id, email: session.user.email } });
    }
    if (!environment.e2e.enabled) storeKnownSession(this.authSession());
    if (changed) {
      this.identityVersion.update((version) => version + 1);
      // Synchronous invalidation also catches U→W→U between signal effect runs.
      // Initial restoration must not erase the same tab's live redirect handle.
      if (this.initialized) this.identityChanged.next();
    }
  }
}

interface E2eSessionResponse {
  accessToken: string;
  userId: string;
  email: string;
  expiresAt: number;
}

function sameSession(current: AuthSession | null, next: AuthSession | null): boolean {
  return current?.id === next?.id
    && current?.user.id === next?.user.id
    && current?.user.email === next?.user.email;
}

function nowInSeconds(): number {
  return Date.now() / 1000;
}

function readKnownSession(): AuthSession | null {
  try {
    const { id, user } = JSON.parse(rememberAwareStorage.getItem(SESSION_STORAGE_KEY) ?? 'null') ?? {};
    return typeof id === 'string' && typeof user?.id === 'string' && typeof user.email === 'string'
      ? { id, user: { id: user.id, email: user.email } } : null;
  } catch {
    return null;
  }
}

function storeKnownSession(session: AuthSession | null): void {
  try {
    if (session) rememberAwareStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(session));
    else rememberAwareStorage.removeItem(SESSION_STORAGE_KEY);
  } catch {
    // Storage unavailable: the next start asks the service instead.
  }
}

function readE2eSession(): ActiveSession | null {
  const raw = rememberAwareStorage.getItem(e2eStorageKey);
  if (raw === null) {
    return null;
  }
  try {
    return JSON.parse(raw) as ActiveSession;
  } catch {
    rememberAwareStorage.removeItem(e2eStorageKey);
    return null;
  }
}

function makeE2eSession(response: E2eSessionResponse): ActiveSession {
  return {
    id: 'e2e-session',
    access_token: response.accessToken,
    expires_at: response.expiresAt,
    user: { id: response.userId, email: response.email },
  };
}

/** Never shows provider messages. */
function authErrorMessage(error: unknown): string {
  const { status, code } = error instanceof AuthRequestError ? error : { status: -1, code: '' };
  if (status === 429) return 'Too many attempts. Wait a moment and try again.';
  if (status === 0 || status >= 500) {
    return 'Unable to reach the authentication service. Check your connection and try again.';
  }
  if (code.startsWith('USER_ALREADY_EXISTS')) return 'An account with this email already exists.';
  switch (code) {
    case 'INVALID_EMAIL_OR_PASSWORD': return 'Invalid email or password.';
    case 'INVALID_PASSWORD': return 'Current password is incorrect.';
    case 'PASSWORD_TOO_SHORT': return 'Password must be at least 8 characters.';
    case 'EMAIL_PASSWORD_SIGN_UP_DISABLED': return 'New accounts are not available.';
    default: return 'Unable to complete that action. Please try again.';
  }
}
