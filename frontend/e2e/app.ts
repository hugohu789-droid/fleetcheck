import { expect, type Locator, type Page } from '@playwright/test'

/** An element by its data-test name, as the unit tests find it. */
export const at = (page: Page | Locator, test: string) => page.locator(`[data-test="${test}"]`)

/** Signs in with one of the buttons on the sign-in page. */
export async function signInAs(page: Page, name: string) {
  await page.goto('/login')
  await page.getByRole('button', { name: `Sign in as ${name}` }).click()
  await expect(at(page, 'page-title')).toBeVisible()
}

export async function signOut(page: Page) {
  await at(page, 'user-menu').click()
  await at(page, 'sign-out').click()
  await page.waitForURL('**/login')
}

/** Chooses from a Naive UI select, whose list is drawn at the end of the page. */
export async function choose(page: Page, select: Locator, option: string) {
  await select.click()
  await page.locator('.n-base-select-option').getByText(option, { exact: true }).click()
}

/** Types a day into a date picker and leaves it. */
export async function pickDay(page: Page, picker: Locator, day: string) {
  await picker.locator('input').fill(day)
  await picker.locator('input').press('Enter')
}

/** A day in Auckland, so many days from today, as YYYY-MM-DD. */
export function day(fromToday: number): string {
  const date = new Date(Date.now() + fromToday * 86_400_000)
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Pacific/Auckland' }).format(date)
}

/**
 * Nothing reaches past the window's right edge. Naive UI's layout clips what is too wide instead of scrolling, so the
 * document's own width does not show it.
 */
export async function expectNoOverflow(page: Page, where: string) {
  const tooWide = await page.evaluate(() =>
    [...document.querySelectorAll<HTMLElement>('body *')]
      .filter((el) => {
        // A wide table scrolls sideways in its own box; that box is checked, not what is in it.
        if (el.closest('.n-data-table .n-scrollbar-content')) return false
        const box = el.getBoundingClientRect()
        return box.width > 0 && box.height > 0 && box.right > window.innerWidth + 0.5
      })
      .map((el) => `${el.tagName.toLowerCase()}.${el.className}`),
  )
  expect(tooWide, `${where} is wider than the window`).toEqual([])
}
