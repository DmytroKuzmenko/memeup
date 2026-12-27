import { expect, test } from '@playwright/test';

test('a learner deletes the account and cannot sign in again', async ({ page }) => {
  const email = `e2e-${Date.now()}@example.de`;
  const password = 'correct horse battery';

  await page.goto('/register');
  await page.locator('input[formcontrolname="email"]').fill(email);
  await page.locator('input[formcontrolname="password"]').fill(password);
  await page.locator('button[type="submit"]').click();
  await expect(page).toHaveURL(/\/themes$/);

  await page.getByTestId('account-link').click();
  await expect(page.getByText(email)).toBeVisible();
  await expect(page.getByTestId('delete-account')).toBeDisabled();

  // A wrong password deletes nothing.
  await page.getByTestId('delete-password').fill('wrong password');
  await page.getByTestId('delete-confirm').check();
  await page.getByTestId('delete-account').click();
  await expect(page.getByRole('alert')).toBeVisible();

  await page.getByTestId('delete-password').fill(password);
  await page.getByTestId('delete-account').click();
  await expect(page.getByTestId('account-deleted')).toBeVisible();

  await page.goto('/sign-in');
  await page.locator('input[formcontrolname="email"]').fill(email);
  await page.locator('input[formcontrolname="password"]').fill(password);
  await page.locator('button[type="submit"]').click();
  await expect(page.getByRole('alert')).toBeVisible();
});
