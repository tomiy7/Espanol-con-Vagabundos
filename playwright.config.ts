import { defineConfig, devices } from '@playwright/test';

// Okruzenje i pokretanje: tests/README.md
export default defineConfig({
  testDir: './tests',
  outputDir: './test-results',
  globalSetup: './tests/global-setup.ts',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  // Bez ponavljanja: svaki pad ostaje vidljiv.
  retries: 0,
  workers: process.env.CI ? 1 : 6,
  timeout: 45_000,
  expect: { timeout: 8_000 },
  reporter: [['list'], ['html', { open: 'never' }], ['json', { outputFile: 'test-results/results.json' }]],
  use: {
    baseURL: process.env.BASE_URL ?? 'http://localhost:3100',
    locale: 'sr-RS',
    timezoneId: 'Europe/Belgrade',
    // Dokazi za svaki neuspesan test.
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] } },
    { name: 'firefox', use: { ...devices['Desktop Firefox'] } },
    { name: 'webkit', use: { ...devices['Desktop Safari'] } },
  ],
});
