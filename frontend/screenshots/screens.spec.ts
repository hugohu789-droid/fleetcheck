import { expect, test, type Page } from '@playwright/test'

// Each changed screen, light and dark, at 1440 px and 360 px (docs/design-system.md, section 8).
const widths = [
  { width: 1440, height: 900 },
  { width: 360, height: 780 },
]
const schemes = ['light', 'dark'] as const

async function capture(page: Page, name: string) {
  // Bundled fonts load after the first paint; wait for them so the shot shows Inter, not a fallback.
  await page.evaluate(() => document.fonts.ready)
  await page.screenshot({ path: `screenshots/out/${name}.png`, fullPage: true })
}

for (const colorScheme of schemes) {
  for (const viewport of widths) {
    test.describe(`${colorScheme} ${viewport.width}`, () => {
      // The theme follows the system setting until the user picks one, so the emulated scheme decides it.
      test.use({ colorScheme, viewport })
      const suffix = `${colorScheme}-${viewport.width}`

      test('sign-in and dashboard', async ({ page }) => {
        await page.goto('/login')
        const demoCards = page.locator('[data-test="demo-sign-in"]')
        await expect(demoCards).toHaveCount(5)
        await capture(page, `login-${suffix}`)

        await demoCards.first().click()
        await page.waitForURL('/')
        await expect(page.locator('[data-test="health-version"]')).toBeVisible()
        await capture(page, `dashboard-${suffix}`)

        // Through the menu, not page.goto: a reload ends the mock session, which lives in the page's memory.
        if (viewport.width < 768) await page.locator('[data-test="open-menu"]').click()
        await page.getByRole('menuitem', { name: 'Vehicles' }).click()
        await expect(page.locator('[data-test="coming-soon"]')).toBeVisible()
        // On a phone the menu drawer closes after the click; shoot once it has gone.
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `coming-soon-${suffix}`)
      })
    })
  }
}
