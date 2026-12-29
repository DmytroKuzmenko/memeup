import { expect, test } from '@playwright/test';

test('a visitor starts as a guest and sees the seeded themes', async ({ page }) => {
  await page.goto('/');
  await page.getByTestId('continue-as-guest').click();

  await expect(page).toHaveURL(/\/themes$/);
  await expect(page.getByTestId('themes')).toContainText('Deutsche Bahn');
  await expect(page.getByTestId('save-progress')).toBeVisible();
});

test('the session survives a reload (refresh token rotation)', async ({ page }) => {
  await page.goto('/');
  await page.getByTestId('continue-as-guest').click();
  await expect(page.getByTestId('themes')).toBeVisible();

  await page.reload();

  await expect(page).toHaveURL(/\/themes$/);
  await expect(page.getByTestId('themes')).toContainText('Deutsche Bahn');
});

test('the interface switches language at runtime', async ({ page }) => {
  await page.goto('/');
  // The switcher must show the language actually in use (not just its first option).
  await expect(page.getByTestId('language-switcher')).toHaveValue('en');

  await page.getByTestId('language-switcher').selectOption('de');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Deutsch lernen mit echten Memes');
  await expect(page.locator('html')).toHaveAttribute('lang', 'de');

  await page.getByTestId('language-switcher').selectOption('uk');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Вивчай німецьку через справжні меми');
});

test('the API rejects anonymous game requests', async ({ request }) => {
  const response = await request.get('/api/game/themes');
  expect(response.status()).toBe(401);
});

test('the legal pages open from the footer in every language, without signing in', async ({ page }) => {
  await page.goto('/');
  const pages = {
    de: ['Impressum', 'Datenschutzerklärung', 'Deine Rechte'],
    en: ['Legal notice (Impressum)', 'Privacy policy', 'Your rights'],
    uk: ['Відомості про власника сайту (Impressum)', 'Політика конфіденційності', 'Твої права'],
  };

  for (const [language, [impressum, privacy, rights]] of Object.entries(pages)) {
    await page.getByTestId('language-switcher').selectOption(language);

    await page.getByTestId('impressum-link').click();
    await expect(page).toHaveURL(/\/impressum$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(impressum);
    await expect(page.getByTestId('operator-missing')).toBeVisible();

    await page.getByTestId('privacy-link').click();
    await expect(page).toHaveURL(/\/datenschutz$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(privacy);
    await expect(page.getByTestId('privacy-rights')).toContainText(rights);
  }
});
