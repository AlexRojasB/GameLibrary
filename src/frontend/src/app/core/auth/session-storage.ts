/**
 * GL-06 "Remember me". Device preference for what this app stores about the session:
 * - remembered (default): localStorage, which survives closing the browser or the PWA.
 * - not remembered: this tab's sessionStorage.
 * The session itself is an HttpOnly cookie. Neon gives it the matching lifetime: it
 * persists when remembered and otherwise ends with the browser session.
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
    // Storage unavailable: keep the default.
  }
}

/** Routes session writes to the store chosen by the Remember me preference. */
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
