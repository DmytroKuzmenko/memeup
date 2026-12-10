import { expect, test } from '@playwright/test';

test('home page loads and reaches the API through the web proxy', async ({ page }) => {
  await page.goto('/');

  await expect(page.getByRole('heading', { name: 'MemeUp' })).toBeVisible();
  await expect(page.getByTestId('api-status')).toHaveText(/API \S+ · \w+/);
});

test('a guest can sign in and see the seeded themes', async ({ request }) => {
  const guest = await request.post('/api/auth/guest');
  expect(guest.ok()).toBeTruthy();
  const { accessToken } = await guest.json();

  const themes = await request.get('/api/game/themes', {
    headers: { Authorization: `Bearer ${accessToken}` },
  });

  expect(themes.ok()).toBeTruthy();
  const names = (await themes.json()).map((t: { name: string }) => t.name);
  expect(names).toContain('Deutsche Bahn');
});
