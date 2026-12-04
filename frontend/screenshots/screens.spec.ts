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

// main.ts loads the bundled fonts and theme.css; Vitest mounts App.vue without main.ts, so this checks them.
test('bundled fonts and the shared type rules load', async ({ page }) => {
  await page.goto('/login')
  await expect(page.locator('[data-test="demo-sign-in"]')).toHaveCount(5)
  const result = await page.evaluate(async () => {
    await document.fonts.load('14px "Inter Variable"')
    await document.fonts.load('14px "JetBrains Mono"')
    const loaded = (family: string) =>
      [...document.fonts].some(
        (f) => f.family.replace(/"/g, '') === family && f.status === 'loaded',
      )
    const probe = (tag: string, className = '') => {
      const el = document.createElement(tag)
      el.className = className
      el.textContent = '0123'
      document.body.append(el)
      const style = getComputedStyle(el)
      const out = {
        size: style.fontSize,
        weight: style.fontWeight,
        numeric: style.fontVariantNumeric,
      }
      el.remove()
      return out
    }
    return {
      // fonts.check() is also true when no such face exists, so look for a loaded face by family.
      inter: loaded('Inter Variable'),
      mono: loaded('JetBrains Mono'),
      bodyFont: getComputedStyle(document.body).fontFamily,
      num: probe('span', 'num'),
      caption: probe('span', 'caption'),
      h1: probe('h1'),
    }
  })
  expect(result.inter).toBe(true)
  expect(result.mono).toBe(true)
  expect(result.bodyFont).toMatch(/^"Inter Variable"/)
  expect(result.num.numeric).toBe('tabular-nums')
  expect(result.caption).toMatchObject({ size: '12px', weight: '400' })
  expect(result.h1).toMatchObject({ size: '20px', weight: '600' })
})
