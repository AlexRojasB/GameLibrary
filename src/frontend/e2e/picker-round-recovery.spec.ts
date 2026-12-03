import { expect, test } from '@playwright/test';

test('Skip survives leaving Picker, reload and sign-in; Select closes the round into Picker history', async ({ page, request }) => {
  expect((await request.post('http://127.0.0.1:5218/e2e/reset')).ok()).toBeTruthy();
  async function signIn() {
    await page.goto('/login');
    await page.getByLabel('Email').fill('player@example.com');
    await page.getByLabel('Password', { exact: true }).fill('password123');
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    await expect(page.getByRole('heading', { name: /your game night starts here/i })).toBeVisible();
  }
  await signIn();
  await page.getByRole('link', { name: 'Pick', exact: true }).first().click();
  await page.getByRole('button', { name: 'Filter this pick' }).click();
  const players = page.getByLabel('Player count', { exact: true });
  await players.fill('1');
  await page.getByRole('button', { name: 'Pick a game', exact: true }).click();
  const current = page.getByRole('article', { name: 'Current pick', exact: true });
  await expect(current).toBeVisible();
  const first = await current.getByRole('heading').innerText();
  await page.getByRole('button', { name: 'Skip', exact: true }).click();
  await expect(current.getByRole('heading')).not.toHaveText(first);
  const second = await current.getByRole('heading').innerText();
  const history = page.getByRole('region', { name: 'Shown history', exact: true });
  await expect(history.getByRole('heading', { name: first, exact: true })).toBeVisible();

  async function expectRecovered() {
    await expect(current.getByRole('heading')).toHaveText(second);
    await expect(history.getByRole('heading', { name: first, exact: true })).toBeVisible();
    await expect(page.getByLabel('Mode')).toHaveValue('All');
    await expect(page.getByText('1 picker filter active.', { exact: true })).toBeVisible();
    await expect(history.getByRole('button', { name: 'Select Game', exact: true })).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Another', exact: true })).toHaveCount(0);
  }
  await page.getByRole('link', { name: 'Home', exact: true }).first().click();
  await page.getByRole('link', { name: 'Pick', exact: true }).first().click();
  await expectRecovered();
  await page.reload();
  await expectRecovered();
  await page.getByRole('button', { name: 'Filter this pick' }).click();
  await expect(players).toHaveValue('1');
  await page.getByRole('button', { name: 'Log out', exact: true }).click();
  await signIn();
  await page.getByRole('link', { name: 'Pick', exact: true }).first().click();
  await expectRecovered();

  // Leaving never rejected anything: the round is still open with one Skip and one pending proposal.
  await current.getByRole('button', { name: 'Select Game', exact: true }).click();
  await expect(page.getByText(`${second} selected for Currently Playing. Find it on Home.`, { exact: true })).toBeVisible();
  await expect(history).toHaveCount(0);
  await page.getByRole('link', { name: 'History', exact: true }).click();
  const round = page.locator('.picker-history__round').first();
  await expect(round.getByRole('heading', { name: `Selected ${second}`, exact: true })).toBeVisible();
  await expect(round).toContainText('2 suggestions');
  const rows = round.locator('.picker-history__suggestion');
  await expect(rows).toHaveCount(2);
  await expect(rows.nth(0)).toContainText(first);
  await expect(rows.nth(0)).toContainText('Skipped');
  await expect(rows.nth(1)).toContainText(second);
  await expect(rows.nth(1).locator('.picker-history__disposition')).toHaveText('Selected');
});
