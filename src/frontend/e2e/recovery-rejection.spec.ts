import { expect, test, type BrowserContext } from '@playwright/test';

const sdkKey = 'sb-localhost-auth-token';
const user = { id: 'synthetic-release-user', email: 'synthetic@example.test', aud: 'authenticated',
  app_metadata: {}, user_metadata: {}, created_at: '2026-01-01T00:00:00Z' };
const session = () => ({ access_token: 'synthetic-existing-access', refresh_token: 'synthetic-existing-refresh',
  expires_in: 3600, expires_at: Math.floor(Date.now() / 1000) + 3600, token_type: 'bearer', user });
const implicit = (type: string) => new URLSearchParams({ access_token: 'synthetic-callback-access',
  refresh_token: 'synthetic-callback-refresh', expires_in: '3600', token_type: 'bearer', type }).toString();

interface StartupObservation { reads: number; writes: number }
declare global { interface Window { releaseSdkObservation: StartupObservation } }

test.beforeEach(async ({ context }) => {
  await context.addInitScript(key => {
    window.releaseSdkObservation = { reads: 0, writes: 0 };
    const get = Storage.prototype.getItem;
    const set = Storage.prototype.setItem;
    const remove = Storage.prototype.removeItem;
    Storage.prototype.getItem = function (name) {
      if (name === key) window.releaseSdkObservation.reads++;
      return get.call(this, name);
    };
    Storage.prototype.setItem = function (name, value) {
      if (name === key) window.releaseSdkObservation.writes++;
      return set.call(this, name, value);
    };
    Storage.prototype.removeItem = function (name) {
      if (name === key) window.releaseSdkObservation.writes++;
      return remove.call(this, name);
    };
  }, sdkKey);
  // Block non-local traffic even if the feature accidentally introduces it.
  await context.route('**/*', route => {
    const url = new URL(route.request().url());
    if (['http://127.0.0.1:4200', 'http://127.0.0.1:5218', 'http://localhost:54321'].includes(url.origin)) return route.continue();
    throw new Error('Unexpected non-local request in release Auth fixture');
  });
});

async function fixtures(context: BrowserContext) {
  const state = { callbackAllowed: false, authRequests: 0, signIns: 0 };
  await context.route('http://localhost:54321/auth/v1/**', async route => {
    state.authRequests++;
    expect(state.callbackAllowed).toBe(true);
    expect(new URL(route.request().url()).pathname).toBe('/auth/v1/user');
    expect(route.request().method()).toBe('GET');
    return route.fulfill({ contentType: 'application/json', body: JSON.stringify(user) });
  });
  await context.route('http://127.0.0.1:5218/**', async route => {
    const path = new URL(route.request().url()).pathname;
    let body: unknown;
    if (path === '/e2e/auth/session') {
      state.signIns++;
      expect(route.request().postDataJSON()).toEqual({ email: user.email, password: 'synthetic-password' });
      body = { accessToken: 'synthetic-sign-in-access', userId: user.id, email: user.email,
        expiresAt: Math.floor(Date.now() / 1000) + 3600 };
    } else {
      expect(route.request().method()).toBe('GET');
      if (path === '/auth/me') body = { userId: user.id };
      else if (path === '/currently-playing') body = { videoGame: null, boardGame: null };
      else if (['/library', '/platforms', '/genres', '/video-games', '/board-games', '/play-log'].includes(path)) body = [];
      else throw new Error('Unexpected application API request in release Auth fixture');
    }
    return route.fulfill({ contentType: 'application/json', body: JSON.stringify(body) });
  });
  return state;
}

test('direct recovery entry is scrubbed before SDK startup, with no recovery UI or requests', async ({ page, context }) => {
  const state = await fixtures(context);
  const errors: string[] = [];
  page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
  for (const path of [
    '/forgot-password', '/reset-password?code=synthetic-private-code', '/%72eset-password;extra=value#' + implicit('signup'),
    '/?code=synthetic-private-code', '/#' + implicit('recovery'), '/login#' + implicit('recovery'),
    '/login?type=signup#' + implicit('recovery'), '/health?type=recovery',
    '/login#error=denied&error_description=synthetic-private-code',
  ]) {
    // Each case is a fresh document startup, not an in-document hash navigation.
    await page.goto('about:blank');
    await page.goto(path);
    await expect(page).toHaveURL('/login');
    await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toBeVisible();
    // Positive startup evidence, not just absence of a request: the real factory
    // and SDK have read the ordinary session after main.ts discarded the URL.
    await page.waitForFunction(() => window.releaseSdkObservation.reads > 0);
    expect(await page.evaluate(() => window.releaseSdkObservation.writes)).toBe(0);
    expect(await page.evaluate(key => localStorage.getItem(key), sdkKey)).toBeNull();
    await expect(page.getByRole('link', { name: 'Forgot password?', exact: true })).toHaveCount(0);
    await expect(page.getByRole('button', { name: /Send reset email|Update password/ })).toHaveCount(0);
    expect(state.authRequests).toBe(0);
    expect(state.signIns).toBe(0);
  }
  expect(errors.join(' ')).not.toContain('synthetic-private-code');
  expect(errors.join(' ')).not.toContain('synthetic-callback');
});

test('rejected callbacks preserve an unrelated SDK/application session and stale isolated state', async ({ page, context }) => {
  const state = await fixtures(context);
  await page.goto('/login');
  const saved = JSON.stringify(session());
  await page.evaluate(({ key, saved }) => {
    localStorage.setItem(key, saved);
    localStorage.setItem('game-library-e2e-session', saved);
    localStorage.setItem('game-library-password-recovery', 'synthetic-old-isolated-state');
    localStorage.setItem(key + '-code-verifier', 'synthetic-stale-verifier/recovery');
  }, { key: sdkKey, saved });
  for (const path of ['/reset-password?code=synthetic-private-code', '/login#' + implicit('recovery'), '/?code=synthetic-private-code']) {
    await page.goto('about:blank');
    await page.goto(path);
    await expect(page).toHaveURL('/'); // Ordinary guest guard still applies after rejection.
    await expect(page.getByRole('heading', { name: /your game night starts here/i })).toBeVisible();
    await page.waitForFunction(() => window.releaseSdkObservation.reads > 0);
    expect(await page.evaluate(() => window.releaseSdkObservation.writes)).toBe(0);
    expect(await page.evaluate(key => localStorage.getItem(key), sdkKey)).toBe(saved);
    expect(await page.evaluate(() => localStorage.getItem('game-library-e2e-session'))).toBe(saved);
    expect(await page.evaluate(() => localStorage.getItem('game-library-password-recovery'))).toBe('synthetic-old-isolated-state');
    expect(await page.evaluate(key => localStorage.getItem(key + '-code-verifier'), sdkKey)).toBe('synthetic-stale-verifier/recovery');
    expect(state.authRequests).toBe(0);
    expect(state.signIns).toBe(0);
  }
});

test('ordinary implicit signup still reaches the real SDK and restores on the next entry', async ({ page, context }) => {
  const state = await fixtures(context);
  state.callbackAllowed = true;
  await page.goto('/login#' + implicit('signup'));
  await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toBeVisible();
  await expect.poll(() => page.evaluate(key => localStorage.getItem(key), sdkKey)).not.toBeNull();
  const saved = await page.evaluate(key => localStorage.getItem(key), sdkKey);
  expect(JSON.parse(saved!).access_token).toBe('synthetic-callback-access');
  await expect(page).toHaveURL('/login');
  expect(state.authRequests).toBe(1);
  state.callbackAllowed = false;
  await page.reload();
  await page.waitForFunction(() => window.releaseSdkObservation.reads > 0);
  expect(await page.evaluate(key => localStorage.getItem(key), sdkKey)).toBe(saved);
  expect(state.authRequests).toBe(1);
});

test('GL-07 controls and explicit ordinary sign-in remain functional without recovery initiation', async ({ page, context }) => {
  const state = await fixtures(context);
  await page.goto('/login');
  for (const autocomplete of ['current-password', 'new-password']) {
    const password = page.getByLabel('Password', { exact: true });
    await expect(password).toHaveAttribute('type', 'password');
    await expect(password).toHaveAttribute('autocomplete', autocomplete);
    await page.getByLabel('Email', { exact: true }).fill(user.email);
    await password.fill('synthetic-password');
    await password.press('Tab');
    await page.getByRole('button', { name: 'Show password', exact: true }).press('Enter');
    await expect(password).toHaveAttribute('type', 'text');
    await page.getByRole('button', { name: 'Hide password', exact: true }).press('Space');
    await expect(password).toHaveValue('synthetic-password');
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    expect(state.authRequests + state.signIns).toBe(0);
    await page.getByRole('link', { name: autocomplete === 'current-password' ? 'Create one' : 'Sign in', exact: true }).click();
  }
  await expect(page.getByLabel('Password', { exact: true })).toHaveAttribute('id', 'login-password');
  await page.getByLabel('Email', { exact: true }).fill(user.email);
  await page.getByLabel('Password', { exact: true }).fill('synthetic-password');
  await expect(page.getByLabel('Email', { exact: true })).toHaveValue(user.email);
  await expect(page.getByLabel('Password', { exact: true })).toHaveValue('synthetic-password');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect.poll(() => state.signIns).toBe(1);
  await expect(page.getByRole('heading', { name: /your game night starts here/i })).toBeVisible();
  expect(state.signIns).toBe(1);
  expect(state.authRequests).toBe(0);
});
