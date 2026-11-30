// No Angular or SDK imports: this must run before bootstrap/client construction.
// The normal client supports implicit callbacks, not opaque PKCE/verification
// links. A code alone cannot distinguish recovery from another PKCE purpose.
export function rejectRecoveryCallback(): boolean {
  try {
    const url = new URL(window.location.href);
    const parameters = [url.searchParams, new URLSearchParams(url.hash.slice(1))];
    let path: string;
    try { path = decodeURIComponent(url.pathname); } catch { path = '/reset-password'; }
    const firstSegment = path.split('/').find(Boolean)?.split(';')[0].toLowerCase();
    const rejected = firstSegment === 'reset-password' || firstSegment === 'forgot-password'
      || parameters.some(params =>
        params.getAll('type').some(type => type.trim().toLowerCase() === 'recovery')
        || ['code', 'token', 'token_hash', 'error', 'error_code', 'error_description'].some(key => params.has(key)));
    if (!rejected) return false;

    // Discard the entire envelope, including mixed query/fragment credentials and
    // arbitrary destinations. Never sign out, touch SDK storage or retain a code.
    window.history.replaceState(null, '', '/login');
    return true;
  } catch {
    // If cleanup is unavailable, do not bootstrap/create a client with the raw URL.
    // No original exception/cause: browser errors can contain sensitive URLs.
    throw new Error('Unable to safely discard the authentication callback. Open Sign in again.');
  }
}
