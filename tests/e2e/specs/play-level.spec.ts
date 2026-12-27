import { expect, test, type Page } from '@playwright/test';

/** Answers the current task and moves on; returns the outcome the server reported. */
async function answerAndContinue(page: Page, answer: () => Promise<void>): Promise<string | null> {
  await answer();
  await page.getByTestId('submit-answer').click();
  const feedback = page.getByTestId('feedback');
  await expect(feedback).toBeVisible();
  const outcome = await feedback.getAttribute('data-outcome');
  await page.getByTestId('continue').click();
  return outcome;
}

test('a guest plays the first seeded level through all task types and unlocks the next', async ({ page }) => {
  await page.goto('/');
  await page.getByTestId('continue-as-guest').click();
  await page.getByTestId('theme-card').filter({ hasText: 'Deutsche Bahn' }).click();

  const levels = page.getByTestId('level-card');
  await expect(levels.nth(0)).toHaveAttribute('data-status', 'NotStarted');
  await expect(levels.nth(1)).toHaveAttribute('data-status', 'Locked');

  await levels.nth(0).click();
  await page.getByTestId('start-level').click();

  // 1. TextChoice, then "Erklär's auf Deutsch" switches the explanation in place
  await expect(page.getByTestId('task')).toHaveAttribute('data-task-type', 'TextChoice');
  const lastOption = (await page.getByTestId('choice-option').last().boundingBox())!;
  const submit = (await page.getByTestId('submit-answer').boundingBox())!;
  expect(submit.y - (lastOption.y + lastOption.height)).toBeGreaterThanOrEqual(16); // the button keeps its distance
  await page.getByTestId('choice-option').filter({ hasText: 'delay' }).click();
  await page.getByTestId('submit-answer').click();
  const explanation = page.getByTestId('explanation');
  await expect(explanation).toContainText(/running joke|улюблений жарт|lachen alle/);
  if (await page.getByTestId('explain-in-german').isVisible()) {
    await page.getByTestId('explain-in-german').check();
    await expect(explanation).toContainText('Über die Bahn lachen alle Deutschen.');
    await page.getByTestId('explain-in-german').uncheck(); // the choice is remembered; leave it off
  }
  await page.getByTestId('continue').click();

  // 2. GapFill, typed into the sentence
  await expect(page.getByTestId('task')).toHaveAttribute('data-task-type', 'GapFill');
  expect(await answerAndContinue(page, () => page.getByTestId('gap-input').fill('Verspätung'))).toBe('Correct');

  // 3. Anagram, built from letter tiles
  await expect(page.getByTestId('task')).toHaveAttribute('data-task-type', 'Anagram');
  expect(
    await answerAndContinue(page, async () => {
      for (const letter of ['G', 'L', 'E', 'I', 'S']) {
        await page.getByTestId('anagram-tile').filter({ hasText: letter }).first().click();
      }
    }),
  ).toBe('Correct');

  await expect(page.getByTestId('level-completed')).toBeVisible();
  await expect(page.getByTestId('level-score')).toContainText('30');

  await page.getByRole('link', { name: /levels|Levels|рівнів/ }).first().click();
  await expect(levels.nth(0)).toHaveAttribute('data-status', 'Completed');
  await expect(levels.nth(1)).toHaveAttribute('data-status', 'NotStarted');

  await page.goto('/leaderboard');
  await expect(page.getByTestId('leaderboard')).toContainText('30');
});
