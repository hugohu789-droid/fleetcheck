import { defineConfig, devices } from '@playwright/test'

// PR screenshots (docs/design-system.md, section 8): the app in mock mode, light and dark, at 1440 px
// and 360 px. `npm run screenshots` writes them to screenshots/out/ (git-ignored).
const port = 5175

export default defineConfig({
  testDir: 'screenshots',
  fullyParallel: false,
  reporter: 'list',
  use: { ...devices['Desktop Chrome'], baseURL: `http://localhost:${port}` },
  // Playwright waits until the URL answers before any test starts.
  webServer: {
    command: `npm run dev:mock -- --port ${port} --strictPort`,
    url: `http://localhost:${port}`,
    reuseExistingServer: false,
    timeout: 120_000,
  },
})
