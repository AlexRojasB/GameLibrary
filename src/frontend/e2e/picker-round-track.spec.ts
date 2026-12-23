import { expect, test } from '@playwright/test';

test('a long round scrolls inside its track and keeps the current game in view (GL-45)', async ({ page }) => {
  const games = Array.from({ length: 21 }, (_, index) => ({
    libraryEntryId: `entry-${index}`, gameId: `game-${index}`, gameType: 'BoardGame', name: `Track game ${index + 1}`,
    isFamilyFriendly: false, rating: null, notes: null, platformIds: [], genreIds: [], gameStatus: null,
    progressPercentage: null, minimumPlayers: 2, maximumPlayers: 4, approximateDuration: 30, interactionType: null,
    coverImageUrl: null, coverUploadId: null,
  }));
  let shown = 20;
  await page.route('**/random-picker/rounds/**', (route) => {
    const request = route.request();
    if (request.method() === 'POST') shown++;
    const history = games.slice(0, shown).reverse();
    return route.fulfill({
      headers: { 'access-control-allow-origin': '*', 'access-control-allow-headers': '*', 'access-control-allow-methods': '*' },
      json: {
        mode: 'All', revision: shown, state: 'SUCCESS', result: history[0], history,
        shownLibraryEntryIds: history.map((game) => game.libraryEntryId), proposalUnavailable: false,
        filters: { platformIds: [], genreIds: [], gameStatuses: [], playerCount: null, availableDuration: null,
          interactionTypes: [], ratingMin: null, familyFriendlyOnly: false },
      },
    });
  });

  await page.goto('/login');
  await page.getByLabel('Email').fill('player@example.com');
  await page.getByLabel('Password', { exact: true }).fill('password123');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await page.getByRole('link', { name: 'Pick', exact: true }).first().click();

  const current = page.getByRole('article', { name: 'Current pick', exact: true });
  async function expectCurrentInView(name: string) {
    await expect(current.getByRole('heading', { name, exact: true })).toBeVisible();
    await expect(page.locator('.picker-track__frame')).toBeInViewport({ ratio: 0.95 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
  }
  await expectCurrentInView('Track game 20');
  await page.getByRole('button', { name: 'Skip', exact: true }).click();
  await expectCurrentInView('Track game 21');
});
