import { InjectionToken } from '@angular/core';
import { createClient, SupabaseClient } from '@supabase/supabase-js';

import { environment } from '../../../environments/environment';

/**
 * GL-06 "Remember me". Device preference read by the SDK storage adapter:
 * - remembered (default, previous behavior): the SDK session lives in localStorage
 *   and survives closing the browser or the installed PWA.
 * - not remembered: the SDK session lives in this tab's sessionStorage and is
 *   discarded when the tab/browser/PWA window is closed.
 * The SDK keeps owning the session, refresh and revocation; this only picks where
 * it is persisted. It never stores a password.
 */
export const SESSION_PERSISTENCE_KEY = 'game-library-remember-session';

export function isSessionRemembered(): boolean {
  try {
    return localStorage.getItem(SESSION_PERSISTENCE_KEY) !== 'false';
  } catch {
    return true;
  }
}

export function setSessionRemembered(remember: boolean): void {
  try {
    if (remember) localStorage.removeItem(SESSION_PERSISTENCE_KEY);
    else localStorage.setItem(SESSION_PERSISTENCE_KEY, 'false');
  } catch {
    // Storage unavailable: the SDK falls back to its own behavior.
  }
}

/** Routes SDK session writes to the store chosen by the Remember me preference. */
export const rememberAwareStorage: Pick<Storage, 'getItem' | 'setItem' | 'removeItem'> = {
  getItem: (key) => activeStore().getItem(key),
  setItem: (key, value) => {
    activeStore().setItem(key, value);
    // Never leave a copy in the other store: unchecking Remember me must not keep
    // a long-lived session on disk, and checking it must not split the session.
    inactiveStore().removeItem(key);
  },
  removeItem: (key) => {
    localStorage.removeItem(key);
    sessionStorage.removeItem(key);
  },
};

function activeStore(): Storage {
  return isSessionRemembered() ? localStorage : sessionStorage;
}

function inactiveStore(): Storage {
  return isSessionRemembered() ? sessionStorage : localStorage;
}

export function createSupabaseClient(): SupabaseClient {
  if (!environment.supabaseUrl || !environment.supabaseKey) {
    throw new Error('Supabase client requires environment.supabaseUrl and environment.supabaseKey.');
  }
  return createClient(environment.supabaseUrl, environment.supabaseKey, {
    auth: { storage: rememberAwareStorage },
  });
}

export const SUPABASE_CLIENT = new InjectionToken<SupabaseClient>('Supabase client');
