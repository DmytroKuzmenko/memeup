import { defineConfig, devices } from '@playwright/test';

/**
 * Runs against a live stack.
 * - Locally: start everything with `aspire run` and set E2E_BASE_URL to the web URL from the dashboard.
 * - CI: E2E_START_SERVERS=true makes Playwright start the API and the Angular dev server itself
 *   (the database is migrated and seeded beforehand by MemeUp.MigrationService).
 */
const startServers = process.env['E2E_START_SERVERS'] === 'true';
const apiUrl = 'http://localhost:5180';
const webUrl = 'http://localhost:4200';

export default defineConfig({
  testDir: './specs',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  reporter: process.env['CI'] ? [['github'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? webUrl,
    trace: 'retain-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: {
        ...devices['Desktop Chrome'],
        launchOptions: { executablePath: process.env['E2E_CHROMIUM_PATH'] || undefined },
      },
    },
  ],
  webServer: startServers
    ? [
        {
          command: `dotnet run --project ../../src/MemeUp.Api --no-build --no-launch-profile --urls ${apiUrl}`,
          url: `${apiUrl}/health`,
          // All specs sign in from one address; the limit itself is covered by AuthTests.
          env: { RateLimiting__AuthPermitPerMinute: '1000' },
          timeout: 120_000,
          reuseExistingServer: false,
        },
        {
          command: 'npm start',
          cwd: '../../src/web',
          url: webUrl,
          env: { PORT: '4200', services__api__http__0: apiUrl },
          timeout: 180_000,
          reuseExistingServer: false,
        },
      ]
    : undefined,
});
