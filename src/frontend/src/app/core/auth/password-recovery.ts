import { InjectionToken } from '@angular/core';

// One-shot, transient handoff to the reset page, never router state or persistent app state.
export const RECOVERY_TOKEN = new InjectionToken<() => string | null>('RECOVERY_TOKEN', {
  providedIn: 'root', factory: () => () => null,
});

export function captureRecoveryToken(): () => string | null {
  const url = new URL(window.location.href);
  let token: string | null = null;
  let route = url.pathname;
  try { route = decodeURIComponent(route); } catch { /* A malformed path cannot authorize recovery. */ }
  // Angular recognizes encoded paths, trailing slashes and matrix parameters.
  // Scrub those recovery-route variants too, but authorize only the exact URL.
  if (route.split('/')[1]?.split(';')[0] === 'reset-password') {
    const tokens = url.searchParams.getAll('token');
    if (url.pathname === '/reset-password' && !url.hash && tokens.length === 1 && tokens[0].trim()
      && [...url.searchParams.keys()].every(key => key === 'token')) token = tokens[0];
    // Before router initialization or error reporting.
    window.history.replaceState(null, '', '/reset-password');
  }
  return () => { const value = token; token = null; return value; };
}

export function recoveryRedirect(): string {
  const { protocol, hostname, origin } = window.location;
  if (protocol !== 'https:' && !(protocol === 'http:' && ['localhost', '127.0.0.1', '[::1]'].includes(hostname))) {
    throw new Error('Password recovery requires a secure origin.');
  }
  return origin + '/reset-password';
}

export function recoveryErrorStatus(error: unknown): number {
  return typeof error === 'object' && error !== null && 'status' in error && typeof error.status === 'number'
    ? error.status : 0;
}
