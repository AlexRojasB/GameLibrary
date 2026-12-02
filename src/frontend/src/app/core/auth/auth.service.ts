import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Session } from '@supabase/supabase-js';
import { Subject } from 'rxjs';

import { environment } from '../../../environments/environment';

import { rememberAwareStorage, setSessionRemembered, SUPABASE_CLIENT } from './supabase-client';

export class AuthServiceError extends Error {}

export interface SignUpResult {
  needsEmailConfirmation: boolean;
}

export interface ChangePasswordResult {
  /** False when the password changed but revoking other sessions failed. */
  otherSessionsSignedOut: boolean;
}

const e2eStorageKey = 'game-library-e2e-session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly supabase = inject(SUPABASE_CLIENT);

  private readonly authSession = signal<Session | null>(null);
  private initPromise: Promise<void> | null = null;
  private initialized = false;
  private sessionRevision = 0;
  private readonly identityVersion = signal(0);
  private readonly identityChanged = new Subject<void>();
  readonly generation = this.identityVersion.asReadonly();
  readonly subjectChanges = this.identityChanged.asObservable();

  readonly session = this.authSession.asReadonly();
  readonly isAuthenticated = computed(() => this.authSession() !== null);
  readonly accessToken = computed(() => this.authSession()?.access_token ?? null);

  constructor() {
    if (environment.e2e.enabled) {
      // Mirror Supabase's real cross-tab session notifications in the local fake.
      const listener = (event: StorageEvent) => { if (event.key === e2eStorageKey) this.setSession(readE2eSession()); };
      window.addEventListener('storage', listener);
      inject(DestroyRef).onDestroy(() => window.removeEventListener('storage', listener));
    }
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
    // Chosen before the SDK writes the new session so it lands in the right store.
    setSessionRemembered(remember);
    if (environment.e2e.enabled) {
      await this.signInE2e(email, password);
      return;
    }

    try {
      const { data, error } = await this.supabase.auth.signInWithPassword({ email, password });
      if (error) {
        throw error;
      }
      this.setSession(data.session);
    } catch (error) {
      throw new AuthServiceError(normalizeAuthError(error));
    }
  }

  async signUp(email: string, password: string): Promise<SignUpResult> {
    try {
      const { data, error } = await this.supabase.auth.signUp({ email, password });
      if (error) {
        throw error;
      }
      return { needsEmailConfirmation: data.session === null };
    } catch (error) {
      throw new AuthServiceError(normalizeAuthError(error));
    }
  }

  async signOut(): Promise<void> {
    if (environment.e2e.enabled) {
      this.setSession(null);
      rememberAwareStorage.removeItem(e2eStorageKey);
      return;
    }

    try {
      const { error } = await this.supabase.auth.signOut();
      if (error) {
        throw error;
      }
    } finally {
      this.setSession(null);
    }
  }

  /**
   * GL-08 change password while signed in. The current password is verified by
   * re-authenticating the same account (also satisfying Supabase "secure password
   * change" recency), then the SDK updates the password and revokes the user's
   * other sessions. Already-issued access JWTs elsewhere expire naturally.
   */
  async changePassword(currentPassword: string, newPassword: string): Promise<ChangePasswordResult> {
    const user = this.authSession()?.user;
    if (!user?.email) throw new AuthServiceError('Your session has expired. Sign in again.');
    if (environment.e2e.enabled) throw new AuthServiceError('Password change is not available in this environment.');

    try {
      const { data, error } = await this.supabase.auth.signInWithPassword({ email: user.email, password: currentPassword });
      if (error) throw error;
      if (data.user?.id !== user.id) throw new Error('account changed');
    } catch (error) {
      const message = normalizeAuthError(error);
      throw new AuthServiceError(message === 'Invalid email or password.' ? 'Current password is incorrect.' : message);
    }

    try {
      const { error } = await this.supabase.auth.updateUser({ password: newPassword, current_password: currentPassword });
      if (error) throw error;
    } catch (error) {
      throw new AuthServiceError(normalizeAuthError(error));
    }

    try {
      const { error } = await this.supabase.auth.signOut({ scope: 'others' });
      return { otherSessionsSignedOut: !error };
    } catch {
      return { otherSessionsSignedOut: false };
    }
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

    try {
      this.supabase.auth.onAuthStateChange((_event, session) => {
        this.setSession(session);
      });
      const revision = this.sessionRevision;
      const { data } = await this.supabase.auth.getSession();
      if (revision === this.sessionRevision) this.setSession(data.session);
    } catch {
      this.setSession(null);
    }
  }

  private async signInE2e(email: string, password: string): Promise<void> {
    try {
      const response = await fetch(`${environment.apiBaseUrl}/e2e/auth/session`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email, password }),
      });
      if (!response.ok) {
        throw new Error(`E2E auth failed with ${response.status}.`);
      }
      const body = (await response.json()) as E2eSessionResponse;
      const session = makeE2eSession(body);
      rememberAwareStorage.setItem(e2eStorageKey, JSON.stringify(session));
      this.setSession(session);
    } catch (error) {
      throw new AuthServiceError(normalizeAuthError(error));
    }
  }

  private setSession(session: Session | null): void {
    this.sessionRevision++;
    const changed = (this.authSession()?.user.id ?? null) !== (session?.user.id ?? null);
    // Supabase re-announces the stored session (SIGNED_IN) every time the page
    // becomes visible again, e.g. after returning from the camera or file picker.
    // Keep the same snapshot so session-bound UI state is not reset by a no-op.
    if (!sameSession(this.authSession(), session)) this.authSession.set(session);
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

function sameSession(current: Session | null, next: Session | null): boolean {
  if (current === next) return true;
  if (current === null || next === null) return false;
  return current.access_token === next.access_token
    && current.refresh_token === next.refresh_token
    && current.expires_at === next.expires_at
    && current.user.id === next.user.id
    && current.user.email === next.user.email
    && current.user.updated_at === next.user.updated_at;
}

function readE2eSession(): Session | null {
  const raw = rememberAwareStorage.getItem(e2eStorageKey);
  if (raw === null) {
    return null;
  }
  try {
    return JSON.parse(raw) as Session;
  } catch {
    rememberAwareStorage.removeItem(e2eStorageKey);
    return null;
  }
}

function makeE2eSession(response: E2eSessionResponse): Session {
  return {
    access_token: response.accessToken,
    refresh_token: 'e2e-refresh-token',
    expires_in: Math.max(response.expiresAt - Math.floor(Date.now() / 1000), 0),
    expires_at: response.expiresAt,
    token_type: 'bearer',
    user: {
      id: response.userId,
      app_metadata: {},
      user_metadata: {},
      aud: 'authenticated',
      created_at: new Date(0).toISOString(),
      email: response.email,
    },
  } as Session;
}

function normalizeAuthError(error: unknown): string {
  const message = errorMessage(error).toLowerCase();

  if (message.includes('invalid login credentials') || message.includes('invalid email or password')) {
    return 'Invalid email or password.';
  }
  if (message.includes('already registered') || message.includes('already exists')) {
    return 'An account with this email already exists.';
  }
  if (message.includes('same_password') || message.includes('should be different')) {
    return 'New password must be different from your current password.';
  }
  if (message.includes('reauthentication')) {
    return 'For your security, sign in again before changing your password.';
  }
  if (message.includes('rate limit') || message.includes('too many')) {
    return 'Too many attempts. Wait a moment and try again.';
  }
  if (message.includes('password should be') || message.includes('password must be') || message.includes('weak password')) {
    return 'Password must be at least 6 characters.';
  }
  if (message.includes('failed to fetch') || message.includes('network') || message.includes('unreachable')) {
    return 'Unable to reach the authentication service. Check your connection and try again.';
  }
  return 'Unable to complete that action. Please try again.';
}

function errorMessage(error: unknown): string {
  if (error instanceof Error) {
    return error.message;
  }
  if (typeof error === 'object' && error !== null && 'message' in error) {
    const message = (error as { message?: unknown }).message;
    if (typeof message === 'string') {
      return message;
    }
  }
  return String(error ?? '');
}
