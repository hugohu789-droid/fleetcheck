// Takes pictures of the real app on a local stack with fresh demo data (specs/landing.md, Pictures).
//   npm run pictures                  the three on the public page and in the README
//   npm run pictures -- <folder>      the full set, desktop and phone, light and dark
// E2E_BASE_URL names another port, as for `npm run e2e`.
import { mkdirSync } from 'node:fs'
import path from 'node:path'

import { chromium } from '@playwright/test'

const base = process.env.E2E_BASE_URL ?? 'http://localhost:8080'
if (!['localhost', '127.0.0.1'].includes(new URL(base).hostname))
  throw new Error(`Pictures are taken on localhost only, not ${base}.`)

const folder = process.argv[2]
const assets = path.join(import.meta.dirname, '../src/modules/landing/assets')
const browser = await chromium.launch()

async function settle(page) {
  await page.waitForLoadState('networkidle')
  await page.waitForTimeout(500)
}

async function open(viewport, person, colorScheme = 'light') {
  const context = await browser.newContext({
    viewport,
    colorScheme,
    locale: 'en-NZ',
    timezoneId: 'Pacific/Auckland',
  })
  const page = await context.newPage()
  if (person) {
    await page.goto(`${base}/login`)
    await page.getByRole('button', { name: `Sign in as ${person}` }).click()
    await page.locator('[data-test="page-title"]').waitFor()
    await settle(page)
  }
  return page
}

async function go(page, url) {
  await page.goto(base + url)
  await settle(page)
}

async function openVehicle(page, plate) {
  await go(page, `/vehicles?search=${plate}`)
  await page.getByRole('link', { name: plate }).click()
  await page.locator('[data-test="due-item"]').first().waitFor()
  await settle(page)
}

if (folder) {
  mkdirSync(folder, { recursive: true })
  const sizes = {
    desktop: { width: 1440, height: 900 },
    phone: { width: 360, height: 740 },
  }
  for (const [size, viewport] of Object.entries(sizes)) {
    const shot = (page, name, options) =>
      page.screenshot({ path: path.join(folder, `${size}-${name}.png`), ...options })
    const visitor = await open(viewport)
    await go(visitor, '/welcome')
    await shot(visitor, 'welcome')
    await go(visitor, '/login')
    await shot(visitor, 'login')

    for (const scheme of ['light', 'dark']) {
      const olivia = await open(viewport, 'Olivia Admin', scheme)
      for (const name of ['vehicles', 'todos', 'costs', 'drivers', 'roles']) {
        await go(olivia, `/${name}`)
        await shot(olivia, `${name}-${scheme}`)
      }
      await go(olivia, '/')
      await shot(olivia, `dashboard-${scheme}`)
      await openVehicle(olivia, 'KFT215')
      await shot(olivia, `vehicle-${scheme}`)
      const compliance = olivia.locator('[data-test="due-item"]').first()
      await compliance.scrollIntoViewIfNeeded()
      await compliance.screenshot({ path: path.join(folder, `${size}-due-item-${scheme}.png`) })
      await olivia.context().close()
    }
    // What a driver sees: one vehicle, and a page they may not open.
    const jack = await open(viewport, 'Jack Driver')
    await go(jack, '/vehicles')
    await shot(jack, 'driver-vehicles')
    await go(jack, '/users')
    await shot(jack, 'driver-no-permission')
  }
} else {
  const shot = (page, name) =>
    page.screenshot({ path: path.join(assets, name), type: 'jpeg', quality: 72 })
  // The menu collapsed, so that the pictures do not show the product's name. A reload opens it again.
  const collapse = async (page) => {
    await page.locator('[data-test="collapse"]').click()
    await settle(page)
  }
  const desktop = await open({ width: 1280, height: 800 }, 'Olivia Admin')
  await collapse(desktop)
  await shot(desktop, 'dashboard.jpg')
  await openVehicle(desktop, 'KFT215')
  await collapse(desktop)
  await shot(desktop, 'vehicle.jpg')
  const phone = await open({ width: 390, height: 780 }, 'Olivia Admin')
  await go(phone, '/costs')
  await shot(phone, 'costs-phone.jpg')
}
await browser.close()
