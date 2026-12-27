// Prepares one meme as a curator, plays it as a guest and saves the screen after every step (started by record.sh).
import { chromium, expect } from '@playwright/test';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { CAPTION } from './model-server.mjs';

const { DEMO_URL: url, DEMO_OUT: out } = process.env;
// The development seed creates this account (src/MemeUp.MigrationService/appsettings.Development.json).
const CURATOR = { email: 'curator@memeup.local', password: 'development-only-password' };
const SOURCE = 'https://github.com/DmytroKuzmenko/memeup/blob/main/tests/e2e/demo/meme.svg';

const browser = await chromium.launch();
try {
  const theme = await prepareContent();
  await play(theme);
} finally {
  await browser.close();
}

/** Draws the meme, sends it through the Pipeline and approves the result, all through the curator API. */
async function prepareContent() {
  const page = await browser.newPage({ viewport: { width: 1200, height: 800 } });
  const font = (await readFile('/font.ttf')).toString('base64');
  const svg = await readFile(new URL('./meme.svg', import.meta.url), 'utf8');
  await page.setContent(
    `<style>@font-face{font-family:Anton;src:url(data:font/ttf;base64,${font})}body{margin:0}svg{display:block}</style>${svg}`,
  );
  await page.evaluate(() => document.fonts.load('84px Anton').then(() => document.fonts.ready));
  const png = await page.screenshot();
  await page.close();

  const context = await browser.newContext({ baseURL: url });
  const call = async (method, path, options = {}) => {
    const response = await context.request.fetch(`/api${path}`, { method, headers, ...options });
    if (!response.ok()) throw new Error(`${method} ${path}: ${response.status()} ${await response.text()}`);
    return response.json();
  };
  let headers = {};
  const session = await call('POST', '/auth/login', { data: CURATOR });
  headers = { authorization: `Bearer ${session.accessToken}` };

  const theme = await call('POST', '/curator/themes', { data: { name: 'Unterwegs', imageUrl: null, status: 'Published' } });
  const draft = { name: 'Zug gegen Schnecke', imageUrl: null, headerText: null, timeLimitSec: 60, status: 'Draft' };
  const level = await call('POST', `/curator/themes/${theme.id}/levels`, { data: draft });
  const media = await call('POST', '/curator/media', { multipart: { file: { name: 'meme.png', mimeType: 'image/png', buffer: png } } });
  const submitted = await call('POST', '/curator/memes', {
    data: { sourceUrl: SOURCE, imageUrl: media.url, attribution: 'MemeUp, own drawing' },
  });

  let meme;
  await expect
    .poll(async () => (meme = await call('GET', `/curator/memes/${submitted.id}`)).status, { timeout: 60_000 })
    .not.toBe('Processing');
  if (meme.status !== 'ReadyForReview') throw new Error(`Pipeline: ${meme.status}: ${meme.latestRun?.error}`);
  // Three of the four drafts keep the recording short.
  await call('POST', `/curator/memes/${meme.id}/approve`, {
    data: { levelId: level.id, taskIndexes: [0, 1, 3], publish: true, version: meme.version },
  });
  await call('PUT', `/curator/levels/${level.id}`, { data: { ...draft, status: 'Published', version: level.version } });
  await context.close();
  return theme.name;
}

async function play(theme) {
  const context = await browser.newContext({
    baseURL: url,
    viewport: { width: 860, height: 960 },
    deviceScaleFactor: 2,
    locale: 'en-GB',
    colorScheme: 'light',
  });
  const page = await context.newPage();
  await mkdir(out, { recursive: true });
  const frames = [];

  /** Keeps the current screen in the recording for `ms`. */
  const show = async (ms) => {
    await page.waitForFunction(() => [...document.images].every((i) => i.complete && i.naturalWidth > 0));
    const file = `${String(frames.length).padStart(3, '0')}.png`;
    await page.screenshot({ path: `${out}/${file}`, animations: 'disabled' });
    frames.push({ file, ms });
  };

  // Screenshots have no mouse pointer, so a ring marks what is clicked.
  const click = async (target, ms = 500) => {
    await target.scrollIntoViewIfNeeded();
    await target.hover();
    const box = await target.boundingBox();
    await page.evaluate(
      ({ x, y }) => {
        const ring = document.createElement('div');
        ring.id = 'demo-pointer';
        ring.style.cssText = `position:fixed;left:${x - 16}px;top:${y - 16}px;width:32px;height:32px;border-radius:50%;
          background:rgb(23 23 26 / .25);border:2px solid rgb(23 23 26 / .7);z-index:99;pointer-events:none`;
        document.body.append(ring);
      },
      { x: box.x + box.width / 2, y: box.y + box.height / 2 },
    );
    await show(ms);
    await page.evaluate(() => document.getElementById('demo-pointer').remove());
    await target.click();
  };

  const type = async (target, text, chunk) => {
    await target.focus();
    for (let i = 0; i < text.length; i += chunk) {
      await page.keyboard.insertText(text.slice(i, i + chunk));
      await show(160);
    }
  };
  const id = (name) => page.getByTestId(name);
  const task = (type) => expect(id('task')).toHaveAttribute('data-task-type', type);
  const correct = () => expect(id('feedback')).toHaveAttribute('data-outcome', 'Correct');

  await page.goto('/');
  await expect(id('continue-as-guest')).toBeVisible();
  await show(1200);
  await click(id('continue-as-guest'));
  await expect(id('themes')).toBeVisible();
  await show(700);
  await click(id('theme-card').filter({ hasText: theme }));
  await expect(id('level-card')).toBeVisible();
  await click(id('level-card'), 800);
  await expect(id('start-level')).toBeVisible();
  await click(id('start-level'), 800);

  await task('TextChoice');
  await show(2600);
  await writeFile(`${out}/still.png`, await page.screenshot({ animations: 'disabled' }));
  await click(id('choice-option').filter({ hasText: 'Schnecke ist schneller' }));
  await click(id('submit-answer'));
  await correct();
  await show(4200);
  await click(id('continue'));

  await task('GapFill');
  await show(900);
  await type(id('gap-input'), 'Verspätung', 2);
  await click(id('submit-answer'));
  await correct();
  await show(1800);
  await click(id('continue'));

  await task('CaptionIt');
  await show(1200);
  await type(id('free-answer'), CAPTION, 4);
  await click(id('submit-answer'), 700);
  await correct();
  await expect(id('grade-score')).toContainText('85');
  await expect(id('grade')).toContainText('Corrected: Nächstes Mal');
  await show(5000);
  await click(id('continue'));

  await expect(id('level-completed')).toBeVisible();
  await show(2500);

  await writeFile(`${out}/frames.json`, JSON.stringify(frames));
  await context.close();
}
