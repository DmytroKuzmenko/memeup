import { expect, test } from '@playwright/test';

// The development seed creates this Curator (MemeUp.MigrationService, appsettings.Development.json).
const CURATOR = { email: 'curator@memeup.local', password: 'development-only-password' };
const TINY_PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);

test('a curator creates a theme and submits a meme to the pipeline', async ({ page }) => {
  await page.goto('/sign-in');
  await page.getByRole('textbox', { name: /email/i }).fill(CURATOR.email);
  await page.getByLabel(/password/i).fill(CURATOR.password);
  await page.getByRole('button', { name: /sign in/i }).click();

  await page.getByTestId('nav-curator').click();
  await expect(page).toHaveURL(/\/curator$/);

  const theme = `E2E ${Date.now()}`;
  await page.getByRole('link', { name: /themes & levels/i }).click();
  await page.getByTestId('new-theme-name').fill(theme);
  await page.getByRole('button', { name: /add theme/i }).click();
  await expect(page.getByTestId('content-themes')).toContainText(theme);

  await page.goto('/curator');
  await page.getByTestId('meme-file').setInputFiles({ name: 'meme.png', mimeType: 'image/png', buffer: TINY_PNG });
  await page.getByRole('button', { name: /send to the pipeline/i }).click();

  await expect(page).toHaveURL(/\/curator\/memes\/[0-9a-f-]+$/);
  await expect(page.getByTestId('meme-status')).toHaveText('Processing');
  await expect(page.getByTestId('pipeline-steps')).toBeVisible(); // no worker runs in e2e: the run waits in the queue
});

test('learners cannot open the curator area', async ({ page }) => {
  await page.goto('/');
  await page.getByTestId('continue-as-guest').click();
  await expect(page.getByTestId('nav-curator')).toHaveCount(0);

  await page.goto('/curator');
  await expect(page).not.toHaveURL(/\/curator/);
});
