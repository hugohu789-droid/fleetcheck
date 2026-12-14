import { defineConfig, devices } from '@playwright/test'

// The demo story on the real app: browser, Nginx, API and PostgreSQL, no mocks (specs/demo-data.md, "Checking the
// demo"). It writes to the demo data, so it runs on a local stack only; `E2E_BASE_URL` names another port.
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:8080'
if (!['localhost', '127.0.0.1'].includes(new URL(baseURL).hostname)) {
  throw new Error(`The demo checks change data, so they run on localhost only, not ${baseURL}.`)
}

export default defineConfig({
  testDir: 'e2e',
  // One after another, in order: the tests share one database, as visitors to the demo do.
  workers: 1,
  fullyParallel: false,
  reporter: 'list',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  use: { ...devices['Desktop Chrome'], baseURL, locale: 'en-NZ', timezoneId: 'Pacific/Auckland' },
})
