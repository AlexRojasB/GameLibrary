/**
 * GL-06 "Remember my account". Separate from Remember me (session persistence):
 * only the sign-in email is kept on this device to prefill the login form. It is
 * never a credential, survives Log out, and is removed when the user opts out.
 */
const REMEMBERED_EMAIL_KEY = 'game-library-remembered-email';

export function getRememberedEmail(): string {
  try {
    return localStorage.getItem(REMEMBERED_EMAIL_KEY) ?? '';
  } catch {
    return '';
  }
}

export function setRememberedEmail(email: string | null): void {
  try {
    const value = email?.trim() ?? '';
    if (value) localStorage.setItem(REMEMBERED_EMAIL_KEY, value);
    else localStorage.removeItem(REMEMBERED_EMAIL_KEY);
  } catch {
    // Storage unavailable: nothing is remembered.
  }
}
