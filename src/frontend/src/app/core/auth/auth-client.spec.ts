import { AuthClient, AuthRequestError } from './auth-client';

describe('AuthClient', () => {
  const client = new AuthClient();
  let request: ReturnType<typeof vi.fn>;
  beforeEach(() => { request = vi.fn(); vi.stubGlobal('fetch', request); });
  afterEach(() => vi.unstubAllGlobals());

  const token = (claims: object) => `header.${btoa(JSON.stringify(claims))}.signature`;
  const respond = (body: unknown, init: ResponseInit = {}) => request.mockResolvedValue(new Response(JSON.stringify(body), init));
  const signedIn = { session: { id: 's1', token: 'opaque' }, user: { id: 'u1', email: 'a@example.test', name: 'A' } };

  it('reads the session and its token, measuring expiry on this device clock', async () => {
    const jwt = token({ iat: 1000, exp: 1900 });
    respond(signedIn, { headers: { 'set-auth-jwt': jwt } });
    const session = await client.getSession();
    expect(session).toMatchObject({ id: 's1', user: { id: 'u1', email: 'a@example.test' }, access_token: jwt });
    expect(JSON.stringify(session)).not.toContain('opaque');
    expect(Math.abs(session!.expires_at - (Date.now() / 1000 + 900))).toBeLessThan(5);
    expect(request).toHaveBeenCalledWith('/api/auth/get-session', expect.objectContaining({ method: 'GET', cache: 'no-store', credentials: 'same-origin' }));
  });

  it('treats a null body as signed out, and a session without a token as a failure', async () => {
    respond(null);
    await expect(client.getSession()).resolves.toBeNull();
    respond(signedIn);
    await expect(client.getSession()).rejects.toMatchObject({ status: 502 });
  });

  it('treats an unreadable token as already expired', async () => {
    respond(signedIn, { headers: { 'set-auth-jwt': 'broken' } });
    expect((await client.getSession())!.expires_at).toBeLessThanOrEqual(Date.now() / 1000);
  });

  it.each([
    ['signIn', () => client.signIn('a@example.test', 'pw', false), 'sign-in/email', { email: 'a@example.test', password: 'pw', rememberMe: false }],
    ['signUp', () => client.signUp('a@example.test', 'pw'), 'sign-up/email', { email: 'a@example.test', password: 'pw', name: 'a@example.test' }],
    ['signOut', () => client.signOut(), 'sign-out', {}],
    ['changePassword', () => client.changePassword('old', 'new'), 'change-password', { currentPassword: 'old', newPassword: 'new', revokeOtherSessions: true }],
    ['requestPasswordReset', () => client.requestPasswordReset('a@example.test', 'https://app.test/reset-password'), 'request-password-reset', { email: 'a@example.test', redirectTo: 'https://app.test/reset-password' }],
    ['resetPassword', () => client.resetPassword('t', 'new'), 'reset-password', { token: 't', newPassword: 'new' }],
  ])('posts %s to its same-origin path', async (_name, act, path, body) => {
    respond({});
    await act();
    expect(request).toHaveBeenCalledExactlyOnceWith(`/api/auth/${path}`, expect.objectContaining({ method: 'POST', body: JSON.stringify(body) }));
  });

  it('exposes only the status and code of a failure', async () => {
    respond({ code: 'INVALID_PASSWORD', message: 'private detail' }, { status: 400 });
    const error = await client.signOut().catch((caught: unknown) => caught);
    expect(error).toBeInstanceOf(AuthRequestError);
    expect(error).toMatchObject({ status: 400, code: 'INVALID_PASSWORD' });
    expect(String(error)).not.toContain('private detail');
  });

  it('keeps the status of a failure page that is not JSON, and reports an unreachable service as 0', async () => {
    request.mockResolvedValue(new Response('<html>', { status: 503 }));
    await expect(client.signOut()).rejects.toMatchObject({ status: 503, code: '' });
    request.mockResolvedValue(new Response('<html>', { status: 200 }));
    await expect(client.getSession()).rejects.toMatchObject({ status: 0 });
    request.mockRejectedValue(new TypeError('Failed to fetch'));
    await expect(client.signOut()).rejects.toMatchObject({ status: 0 });
  });
});
