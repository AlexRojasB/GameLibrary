import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { afterEach, test } from 'node:test';
import { forward, neonAuthBaseUrl } from '../api/auth.mjs';

const base = 'https://auth.example.invalid/neondb/auth';
const app = 'https://app.example.invalid';
const realFetch = globalThis.fetch;
const realError = console.error;
let sent;
function answer(make) { sent = []; globalThis.fetch = async (url, init) => { sent.push({ url, ...init }); return make(); }; }
afterEach(() => { globalThis.fetch = realFetch; console.error = realError; });
const post = (path, init = {}) => new Request(`${app}/api/auth?path=${encodeURIComponent(path)}`, { method: 'POST', body: '{}', ...init });

test('forwards only allowed headers and returns every cookie, the token and no-store', async () => {
  answer(() => new Response('{"ok":true}', { headers: [
    ['set-cookie', 'a=1; Path=/; HttpOnly; Secure'], ['set-cookie', 'b=2; Path=/; HttpOnly; Secure'],
    ['set-auth-jwt', 'token'], ['content-type', 'application/json'], ['cache-control', 'public'], ['x-internal', 'hidden'],
  ] }));
  const response = await forward(post('sign-in/email', { headers: {
    origin: app, cookie: 's=1', 'content-type': 'application/json',
    'x-forwarded-host': 'app.example.invalid', 'x-vercel-id': 'private', authorization: 'Bearer private',
  } }), base);
  assert.equal(sent[0].url, `${base}/sign-in/email`);
  assert.equal(sent[0].redirect, 'manual');
  assert.deepEqual([...sent[0].headers.keys()].sort(), ['content-type', 'cookie', 'origin']);
  assert.equal(response.headers.getSetCookie().length, 2);
  assert.equal(response.headers.get('set-auth-jwt'), 'token');
  assert.equal(response.headers.get('cache-control'), 'no-store');
  assert.equal(response.headers.get('x-internal'), null);
  assert.deepEqual(await response.json(), { ok: true });
});

test('also accepts the original path when the host does not rewrite the URL', async () => {
  answer(() => new Response('null'));
  assert.equal((await forward(new Request(`${app}/api/auth/get-session`), base)).status, 200);
  assert.equal(sent[0].url, `${base}/get-session`);
});

test('reaches no other operation, method or host', async () => {
  answer(() => new Response('null'));
  for (const path of ['', 'admin/list-users', '../admin', 'sign-in/email/../../admin', '//evil.invalid', 'get-session', 'delete-user']) {
    assert.equal((await forward(post(path), base)).status, 404, path);
  }
  assert.equal((await forward(new Request(`${app}/api/auth/sign-out`), base)).status, 404);
  assert.equal(sent.length, 0);
});

test('rejects large bodies, and keeps provider failures without following redirects', async () => {
  answer(() => new Response('{"code":"INVALID_ORIGIN"}', { status: 403 }));
  assert.equal((await forward(post('sign-out', { body: 'x'.repeat(16 * 1024 + 1) }), base)).status, 413);
  assert.equal(sent.length, 0);
  assert.equal((await forward(post('sign-out'), base)).status, 403);
  answer(() => new Response(null, { status: 302, headers: { location: 'https://evil.invalid' } }));
  assert.equal((await forward(post('sign-out'), base)).status, 502);
});

test('an unreachable service or missing configuration reveals nothing', async () => {
  const logged = [];
  console.error = (...values) => logged.push(values.join(' '));
  answer(() => { throw new Error('secret detail'); });
  for (const url of [base, undefined, 'http://auth.example.invalid/auth']) {
    const response = await forward(post('sign-out'), url);
    assert.equal(response.status, 502);
    assert.deepEqual(await response.json(), { code: 'AUTH_UNAVAILABLE' });
  }
  assert.equal(logged.join().includes('secret detail'), false);
});

test('the Auth URL must be HTTPS without credentials, query or fragment', () => {
  assert.equal(neonAuthBaseUrl(base + '/'), base);
  for (const value of [undefined, '', 'auth', 'http://a.invalid', 'https://u:p@a.invalid', base + '?a=1', base + '#a']) {
    assert.throws(() => neonAuthBaseUrl(value), /NEON_AUTH_BASE_URL/);
  }
});

test('Vercel routes auth to the function before the SPA fallback and never caches it', () => {
  const host = JSON.parse(readFileSync(new URL('../vercel.json', import.meta.url), 'utf8'));
  assert.deepEqual(host.rewrites[0], { source: '/api/auth/:path*', destination: '/api/auth?path=:path*' });
  // Vercel applies matching header rules in order; the last value wins.
  const last = host.headers.at(-1);
  assert.equal(last.source, '/api/(.*)');
  assert.deepEqual(last.headers, [{ key: 'Cache-Control', value: 'no-store' }]);
});
