import { expect, test } from '@playwright/test';

import { email, expectValidSession, mockAuthenticatedNavigation, password } from './fixtures/authenticated-navigation';

// GL-06/GL-08 frontend-only regressions; Auth/API are mocked by the shared fixture.
test.beforeEach(async ({ context }) => { await mockAuthenticatedNavigation(context); });

async function signInWith(page: import('@playwright/test').Page, options: { keepSignedIn: boolean; rememberEmail: boolean }) {
  await page.goto('/login');
  await page.getByLabel('Email', { exact: true }).fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByLabel('Keep me signed in').setChecked(options.keepSignedIn);
  await page.getByLabel('Remember my account').setChecked(options.rememberEmail);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page).toHaveURL('/');
}

test('Keep me signed in persists the session across a new window', async ({ page, context }) => {
  await signInWith(page, { keepSignedIn: true, rememberEmail: false });
  await expectValidSession(page);
  const reopened = await context.newPage();
  await reopened.goto('/');
  await expect(reopened.getByRole('heading', { name: /your game night starts here/i })).toBeVisible();
});

test('without Keep me signed in the session survives reload but not a new window', async ({ page, context }) => {
  await signInWith(page, { keepSignedIn: false, rememberEmail: false });
  expect(await page.evaluate(() => localStorage.getItem('game-library-e2e-session'))).toBeNull();
  await page.reload();
  await expect(page.getByRole('heading', { name: /your game night starts here/i })).toBeVisible();
  const reopened = await context.newPage();
  await reopened.goto('/');
  await expect(reopened).toHaveURL('/login');
});

test('Remember my account prefills Sign in after Log out and is independent of the session', async ({ page }) => {
  await signInWith(page, { keepSignedIn: false, rememberEmail: true });
  await page.getByRole('button', { name: 'Log out' }).click();
  await expect(page).toHaveURL('/login');
  await expect(page.getByLabel('Email', { exact: true })).toHaveValue(email);
  await expect(page.getByLabel('Remember my account')).toBeChecked();
  await expect(page.getByLabel('Keep me signed in')).not.toBeChecked();
  await page.getByLabel('Remember my account').uncheck();
  await page.reload();
  await expect(page.getByLabel('Email', { exact: true })).toHaveValue('');
});

test('the account link opens Change password with hidden fields', async ({ page }) => {
  await signInWith(page, { keepSignedIn: true, rememberEmail: false });
  await page.getByRole('link', { name: `Account settings for ${email}` }).click();
  await expect(page).toHaveURL('/account');
  await expect(page.getByRole('heading', { name: 'Change password' })).toBeVisible();
  for (const label of ['Current password', 'New password', 'Confirm new password']) {
    await expect(page.getByLabel(label, { exact: true })).toHaveAttribute('type', 'password');
  }
  await page.getByRole('button', { name: 'Update password' }).click();
  await expect(page.getByText('Enter your current password.')).toBeVisible();
});
