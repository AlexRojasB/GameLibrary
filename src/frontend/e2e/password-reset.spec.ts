import { expect, test, type BrowserContext } from '@playwright/test';

import { expectValidSession, mockAuthenticatedNavigation, primary, signIn, watchLoginActivations, expectNoLoginActivation } from './fixtures/authenticated-navigation';

// Same-origin boundary fixture: the application uses its real auth client. No email
// or hosted call is made.
async function mockAuth(context: BrowserContext) {
  const fixture = { requestStatus: 200, updates: 0, usedTokens: new Set<string>() };
  await context.route('**/api/auth/**', async route => {
    const req = route.request();
    const url = new URL(req.url());
    expect(url.origin).toBe('http://127.0.0.1:4200');
    expect(req.headers()['referer']).toBeUndefined(); // The token must not become a request referrer.
    const json = async (body: unknown, status = 200) => route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(body) });
    if (url.pathname === '/api/auth/request-password-reset') {
      expect(req.postDataJSON().redirectTo).toBe('http://127.0.0.1:4200/reset-password');
      return json(fixture.requestStatus === 200 ? { status: true } : { message: 'Private provider details' }, fixture.requestStatus);
    }
    if (url.pathname === '/api/auth/reset-password') {
      const { token, newPassword } = req.postDataJSON();
      if (token !== 'synthetic-recovery-token' || fixture.usedTokens.has(token)) return json({ code: 'INVALID_TOKEN', message: 'Private provider details' }, 400);
      expect(newPassword).toBe('synthetic-new-password');
      fixture.usedTokens.add(token);
      fixture.updates++;
      return json({ status: true });
    }
    throw new Error('Unexpected mocked Auth operation');
  });
  return fixture;
}

test('requests recovery with neutral confirmation, safe rate-limit feedback and no arbitrary redirect', async ({ page, context }) => {
  const fixture = await mockAuth(context);
  await page.goto('/login');
  await page.getByRole('link', { name: 'Forgot password?', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Forgot password?', exact: true })).toBeVisible();
  fixture.requestStatus = 429;
  await page.getByLabel('Email', { exact: true }).fill('synthetic@example.test');
  await page.getByRole('button', { name: 'Send reset email', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('Too many requests');
  await expect(page.getByRole('alert')).not.toContainText('Private provider');
  fixture.requestStatus = 200;
  await page.getByRole('button', { name: 'Send reset email', exact: true }).click();
  const message = 'If an account exists for that email address, you will receive a password reset email. Check your inbox and spam folder.';
  await expect(page.getByRole('status')).toHaveText(message);
  await page.goto('/forgot-password?redirectTo=https://evil.test');
  await page.getByLabel('Email', { exact: true }).fill('missing@example.test');
  await page.getByRole('button', { name: 'Send reset email', exact: true }).click();
  await expect(page.getByRole('status')).toHaveText(message);
  expect(fixture.updates).toBe(0);
});

test('updates the password once from an emailed link, keeps the signed-in session, and rejects used links', async ({ page, context }) => {
  const fixture = await mockAuth(context);
  await page.goto('/forgot-password');
  // Existing normal session for another account, in the harness's fake auth storage.
  const ordinarySession = await page.evaluate(() => {
    const value = JSON.stringify({ access_token: 'synthetic-ordinary-access-token', refresh_token: 'synthetic-ordinary-refresh-token',
      token_type: 'bearer', expires_in: 3600, expires_at: Math.floor(Date.now() / 1000) + 3600,
      user: { id: 'ordinary-unrelated-user', email: 'ordinary@example.test', app_metadata: {}, user_metadata: {}, aud: 'authenticated', created_at: '2026-01-01T00:00:00Z' } });
    localStorage.setItem('game-library-e2e-session', value);
    return value;
  });
  await page.goto('/reset-password?token=synthetic-recovery-token');
  const password = page.getByLabel('New password', { exact: true });
  await expect(password).toBeVisible();
  await expect(page).toHaveURL('http://127.0.0.1:4200/reset-password');
  await expect(password).toHaveAttribute('type', 'password');
  await expect(password).toHaveAttribute('autocomplete', 'new-password');
  await password.fill('short');
  await page.getByRole('button', { name: 'Update password', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('at least 8 characters');
  expect(fixture.updates).toBe(0);
  await password.fill('synthetic-new-password');
  await password.press('Tab');
  const show = page.getByRole('button', { name: 'Show password', exact: true });
  await expect(show).toBeFocused();
  await expect(show).toHaveAttribute('type', 'button');
  await expect(show).toHaveAttribute('aria-controls', 'reset-password');
  await expect(show).toHaveAccessibleName('Show password');
  await expect(show).toHaveText('');
  await expect(show.locator('svg')).toHaveAttribute('aria-hidden', 'true');
  await expect(show.locator('svg')).toHaveAttribute('focusable', 'false');
  await expect(show.locator('svg line')).toHaveCount(0);
  expect(await show.evaluate(button => button.matches(':focus-visible'))).toBe(true);
  expect(await show.evaluate(button => parseFloat(getComputedStyle(button).outlineWidth))).toBeGreaterThan(0);
  const box = await show.boundingBox();
  expect(box!.width).toBeGreaterThanOrEqual(44);
  expect(box!.height).toBeGreaterThanOrEqual(44);
  await show.press('Enter');
  await expect(password).toHaveAttribute('type', 'text');
  const hide = page.getByRole('button', { name: 'Hide password', exact: true });
  await expect(hide).toBeFocused();
  await expect(hide).toHaveAccessibleName('Hide password');
  await expect(hide.locator('svg line')).toHaveCount(1);
  await hide.press('Space');
  await expect(show).toBeFocused();
  await expect(password).toHaveAttribute('type', 'password');
  await expect(show.locator('svg line')).toHaveCount(0);
  await expect(password).toHaveValue('synthetic-new-password');
  expect(fixture.updates).toBe(0); // Neither keyboard activation submitted the valid form.
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.getByRole('button', { name: 'Update password', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toBeVisible();
  await expect(page.getByRole('status')).toHaveText('Password updated. Sign in with your new password.');
  expect(await page.evaluate(() => localStorage.getItem('game-library-e2e-session'))).toBe(ordinarySession);
  expect(fixture.updates).toBe(1);
  // The service, not the page, knows that a token was used: it says so on submit.
  await page.goto('/reset-password?token=synthetic-recovery-token');
  await password.fill('synthetic-new-password');
  await page.getByRole('button', { name: 'Update password', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('invalid, expired or already used');
  await expect(page.getByRole('alert')).not.toContainText('Private provider');
  await expect(password).toHaveCount(0);
  expect(await page.evaluate(() => localStorage.getItem('game-library-e2e-session'))).toBe(ordinarySession);
  // Neon sends expired and unknown links back with an error instead of a token.
  await page.goto('/reset-password?error=INVALID_TOKEN');
  await expect(page).toHaveURL('http://127.0.0.1:4200/reset-password');
  await expect(page.getByRole('alert')).toContainText('invalid, expired or already used');
  await page.getByRole('link', { name: 'Request another reset email', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Forgot password?', exact: true })).toBeVisible();
  expect(fixture.updates).toBe(1);
});

test('recovery then sign-in, Home and Back preserves the valid session without reopening Sign in', async ({ page, context }) => {
  const normal = await mockAuthenticatedNavigation(context);
  const recovery = await mockAuth(context);
  await page.goto('/forgot-password');
  await page.getByLabel('Email', { exact: true }).fill('synthetic@example.test');
  await page.getByRole('button', { name: 'Send reset email', exact: true }).click();
  await expect(page.getByRole('status')).toContainText('If an account exists');
  await page.goto('/reset-password?token=synthetic-recovery-token');
  await page.getByLabel('New password', { exact: true }).fill('synthetic-new-password');
  await page.getByRole('button', { name: 'Update password', exact: true }).click();
  await expect(page.getByRole('status')).toHaveText('Password updated. Sign in with your new password.');
  const length = await page.evaluate(() => history.length);
  await signIn(page);
  await expectValidSession(page);
  const session = await page.evaluate(() => localStorage.getItem('game-library-e2e-session'));
  await watchLoginActivations(page);
  await page.goBack();
  // Capture screen and session separately: a login screen is not proof of logout.
  const evidence = await page.evaluate(() => ({ pathname: location.pathname,
    authenticated: !!JSON.parse(localStorage.getItem('game-library-e2e-session') ?? 'null'),
    completionFlagInHistory: history.state?.passwordResetComplete === true }));
  await test.info().attach('back-evidence', { body: JSON.stringify(evidence), contentType: 'application/json' });
  expect(await page.evaluate(() => localStorage.getItem('game-library-e2e-session'))).toBe(session);
  await expectValidSession(page);
  await expect(page.getByRole('heading', { name: 'Sign in', exact: true })).toHaveCount(0);
  // The preceding email-request screen is public by GL-08; do not erase it or
  // invent a global history skip. The submitted Sign in entry was replaced.
  await expect(page.getByRole('heading', { name: 'Forgot password?', exact: true })).toBeVisible();
  await expectNoLoginActivation(page);
  expect(await page.evaluate(() => history.length)).toBe(length);
  await page.goForward();
  await expect(page).toHaveURL('/');
  await expectValidSession(page);
  await primary(page, 'Library'); // Real interceptor must also send the same token.
  await expect(page.getByRole('heading', { name: 'Browse the shelf.', exact: true })).toBeVisible();
  await expectNoLoginActivation(page);
  expect(normal.signIns).toBe(1);
  expect(normal.authenticatedReads).toBeGreaterThan(0);
  expect(recovery.updates).toBe(1);
});
