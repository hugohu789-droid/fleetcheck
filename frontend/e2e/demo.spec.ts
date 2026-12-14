import { expect, test } from '@playwright/test'

import { defaultName } from '../src/shared/brandDefaults'

import { at, choose, day, expectNoOverflow, pickDay, signInAs, signOut } from './app'

// The walkthrough of the README, on the real API. Run on demo data nobody has changed: restart the API first, which
// writes a changed demo organisation again. The API limits sign-ins to one account in a minute:
// leave a minute between two runs.
const van = 'KFT215'

test.beforeAll(async ({ request }) => {
  // The API needs a few seconds after a restart.
  await expect
    .poll(async () => (await request.get('/api/auth/demo-accounts')).status(), {
      message: 'the stack is up, in demo mode',
      timeout: 45_000,
    })
    .toBe(200)
})

test('the public page leads to the demo, and a deep link still asks to sign in', async ({
  page,
}) => {
  await page.goto('/')
  await expect(page).toHaveURL(/\/welcome$/)
  await expect(page).toHaveTitle(process.env.VITE_BRAND_NAME || defaultName)
  await expect(at(page, 'demo-banner')).toContainText(
    'Shared demo. Use sample data only. Changes may be reset.',
  )
  // Its words can be read: the page's link colour once hid them on the button.
  const [text, button] = await at(page, 'try-demo').evaluate((el) => {
    const style = getComputedStyle(el)
    return [style.color, style.backgroundColor]
  })
  expect(text).not.toBe(button)
  await at(page, 'try-demo').click()
  await expect(page).toHaveURL(/\/login$/)

  await page.goto('/vehicles?complianceStatus=overdue')
  await expect(page).toHaveURL(/\/login\?redirect=/)
  await page.getByRole('button', { name: 'Sign in as Olivia Admin' }).click()
  await expect(page).toHaveURL(/\/vehicles\?complianceStatus=overdue$/)
})

test('every dashboard count opens as many vehicles', async ({ page }) => {
  await signInAs(page, 'Olivia Admin')
  for (const key of ['overdue', 'dueSoon', 'notRoadLegal', 'unknown', 'ok']) {
    const card = at(page, `dashboard-card-${key}`)
    const count = Number(await at(card, 'dashboard-count').textContent())
    await card.click()
    await expect(at(page, 'page-title')).toHaveText('Vehicles')
    await expect(page.locator('tbody .plate-link')).toHaveCount(count)
    // Archived vehicles are in no count and no list, unless asked for.
    await expect(page.getByText('KFT099')).toHaveCount(0)
    await page.goBack()
    await expect(at(page, 'page-title')).toHaveText('Dashboard')
  }
})

test('a new WoF record settles the overdue van everywhere, and nothing else', async ({ page }) => {
  await signInAs(page, 'Olivia Admin')
  const overdue = at(at(page, 'dashboard-card-overdue'), 'dashboard-count')
  await expect(
    overdue,
    `${van} is overdue; restart the API to write the demo data again`,
  ).toHaveText('1')
  await page.goto('/todos')
  const todos = page.locator('tbody tr')
  await expect(todos.first()).toBeVisible()
  const before = await todos.count()
  await expect(page.locator('tbody')).toContainText(van)

  await page.goto('/')
  await at(page, 'dashboard-card-overdue').click()
  await page.getByRole('link', { name: van }).click()
  const wof = at(page, 'due-item').filter({ hasText: 'Warrant of Fitness' })
  await expect(wof).toContainText('Overdue')
  await expect(wof).toContainText('WoF expired on')
  await expect(at(wof, 'due-source')).toHaveAttribute('href', /nzta\.govt\.nz/)

  await at(wof, 'due-add-record').click()
  const drawer = page.locator('.n-drawer')
  await pickDay(page, at(drawer, 'issued-on'), day(0))
  await pickDay(page, at(drawer, 'expiry'), day(365))
  await at(drawer, 'submit').click()
  await expect(drawer).toHaveCount(0)

  // At once, and the same after a reload.
  for (const reload of [false, true]) {
    if (reload) await page.reload()
    await expect(wof).toContainText('OK')
    await expect(at(page, 'vehicle-tags')).not.toContainText('Not road legal')
  }
  await page.goto('/vehicles?complianceStatus=overdue')
  await expect(at(page, 'empty-title')).toBeVisible()
  await page.goto('/')
  await expect(overdue).toHaveText('0')
  await page.goto('/todos')
  await expect(todos).toHaveCount(before - 1)
  await expect(page.locator('tbody')).not.toContainText(van)
})

test('a rental car has a CoF, and RUC says what is left from which reading', async ({ page }) => {
  await signInAs(page, 'Bella Admin')
  await page.goto('/vehicles?search=HBR520')
  await page.getByRole('link', { name: 'HBR520' }).click()
  const items = at(page, 'due-item')
  await expect(items.filter({ hasText: 'Certificate of Fitness' })).toHaveCount(1)
  await expect(items.filter({ hasText: 'Registration' })).toHaveCount(1)
  await expect(items.filter({ hasText: 'Warrant of Fitness' })).toHaveCount(0)
  await expect(at(items.filter({ hasText: 'Road user charges' }), 'due-distance')).toHaveText(
    /^9,100 km left, counted from the reading of \d{1,2} \w+ \d{4}\.$/,
  )
})

test('a driver adds fuel to their own vehicle, and the manager sees it in the total', async ({
  page,
}) => {
  const total = async () =>
    Number((await at(page, 'log-total').textContent())!.replace(/[^\d.]/g, ''))
  await signInAs(page, 'Olivia Admin')
  await page.goto('/costs')
  await expect(at(page, 'log-total')).toBeVisible()
  const before = await total()
  await signOut(page)

  await signInAs(page, 'Jack Driver')
  await expect(at(page, 'sidebar')).not.toContainText('Users')
  await page.goto('/users')
  await expect(at(page, 'forbidden')).toBeVisible()
  await expect(at(page, 'demo-banner')).toBeInViewport()
  await page.goto('/vehicles')
  await expect(page.locator('tbody .plate-link')).toHaveText(['KFT202'])
  await page.getByRole('link', { name: 'KFT202' }).click()
  await at(page, 'add-entry').click()
  const drawer = page.locator('.n-drawer')
  await choose(page, at(drawer, 'entry-type'), 'Fuel')
  await at(drawer, 'entry-litres').locator('input').fill('41.5')
  await at(drawer, 'entry-amount').locator('input').fill('83.25')
  // Twice, as an impatient thumb does: one entry.
  await at(drawer, 'submit').dblclick()
  await expect(drawer).toHaveCount(0)
  await expect(at(page, 'vehicle-log')).toContainText('83.25')
  await signOut(page)

  await signInAs(page, 'Olivia Admin')
  await page.goto('/costs')
  await expect(at(page, 'log-total')).toBeVisible()
  expect(await total()).toBeCloseTo(before + 83.25, 2)
  await expect(page.locator('tbody')).toContainText('Jack Driver')
})

test('changing organisation leaves nothing of the first one behind', async ({ page }) => {
  const plates = () => page.locator('tbody .plate-link').allTextContents()
  await signInAs(page, 'Olivia Admin')
  await page.goto('/vehicles')
  await expect(page.locator('tbody .plate-link').first()).toBeVisible()
  const kauri = await plates()
  await page.getByRole('link', { name: 'KFT215' }).click()
  await expect(at(page, 'page-title')).toHaveText('KFT215')
  const vanPage = page.url()
  await signOut(page)

  await signInAs(page, 'Bella Admin')
  await page.locator('[data-test="sidebar"] a[href="/vehicles"]').click()
  await expect(page.getByRole('link', { name: 'HBR520' })).toBeVisible()
  expect((await plates()).filter((plate) => kauri.includes(plate))).toEqual([])
  // Even the exact address of the other organisation's van shows nothing of it.
  await page.goto(vanPage)
  await expect(at(page, 'sidebar')).toBeVisible()
  await page.waitForLoadState('networkidle')
  await expect(page.locator('body')).not.toContainText('KFT215')
  // Nor does going back through what the browser remembers, after signing out.
  await signOut(page)
  await page.goBack()
  await expect(page).toHaveURL(/\/(login|welcome)/)
  await expect(page.locator('body')).not.toContainText('HBR520')
})

test.describe('on a phone, 360 px wide', () => {
  test.use({ viewport: { width: 360, height: 740 }, hasTouch: true, isMobile: true })

  test('finds, adds and edits a vehicle, and reads the to-dos', async ({ page }) => {
    const plate = `T${String(Date.now()).slice(-5)}`
    await signInAs(page, 'Olivia Admin')
    await at(page, 'open-menu').click()
    await page.locator('.n-drawer a[href="/vehicles"]').click()
    await at(page, 'vehicle-search').locator('input').fill('KFT303')
    await expect(at(page, 'data-card')).toHaveCount(1)
    await page.getByRole('link', { name: 'KFT303' }).click()
    await expect(at(page, 'due-item').first()).toBeVisible()
    await expectNoOverflow(page, 'vehicle page')

    await page.goto('/vehicles')
    await at(page, 'add-vehicle').click()
    const drawer = page.locator('.n-drawer')
    await at(drawer, 'plate').locator('input').fill(plate)
    await at(drawer, 'make').locator('input').fill('Toyota')
    await at(drawer, 'model').locator('input').fill('Hiace')
    await at(drawer, 'year').locator('input').fill('2020')
    await at(drawer, 'gvm').locator('input').fill('3000')
    await choose(page, at(drawer, 'use'), 'Commercial')
    await choose(page, at(drawer, 'fuel'), 'Diesel')
    await expectNoOverflow(page, 'vehicle form')
    // With a keyboard over half of the screen, the buttons can still be scrolled to.
    await page.setViewportSize({ width: 360, height: 400 })
    await at(drawer, 'submit').scrollIntoViewIfNeeded()
    await expect(at(drawer, 'submit')).toBeInViewport()
    await page.setViewportSize({ width: 360, height: 740 })
    await at(drawer, 'submit').click()
    await expect(at(page, 'page-title')).toHaveText(plate)
    // Nothing is recorded yet: missing, never OK.
    await expect(at(page, 'vehicle-tags')).toContainText('Unknown')

    await at(page, 'edit-vehicle').click()
    await at(drawer, 'model').locator('input').fill('Hiace ZL')
    await at(drawer, 'submit').click()
    await expect(at(page, 'page-subtitle')).toContainText('Hiace ZL')

    await page.goto('/todos')
    await expect(at(page, 'data-card').first()).toBeVisible()
    await expectNoOverflow(page, 'to-dos')
  })

  test('a driver adds a repair to their vehicle, and finds it again', async ({ page }) => {
    await signInAs(page, 'Jack Driver')
    await page.goto('/vehicles')
    await page.getByRole('link', { name: 'KFT202' }).click()
    await at(page, 'add-entry').click()
    const drawer = page.locator('.n-drawer')
    await choose(page, at(drawer, 'entry-type'), 'Repair')
    await at(drawer, 'entry-description').locator('textarea').fill('Puncture repair')
    await at(drawer, 'entry-amount').locator('input').fill('47.15')
    await expectNoOverflow(page, 'cost form')
    // With a keyboard over half of the screen, the button can still be reached.
    await page.setViewportSize({ width: 360, height: 400 })
    await at(drawer, 'submit').scrollIntoViewIfNeeded()
    await expect(at(drawer, 'submit')).toBeInViewport()
    await at(drawer, 'submit').click()
    await expect(drawer).toHaveCount(0)
    await page.setViewportSize({ width: 360, height: 740 })
    await page.reload()
    await expect(at(page, 'vehicle-log')).toContainText('47.15')
    await expectNoOverflow(page, 'vehicle page with a log')
  })
})

test('main pages fit 360 to 1920 px, light and dark', async ({ page }) => {
  test.slow()
  const paths = ['/', '/vehicles', '/todos', '/costs', '/maintenance', '/drivers', '/users']
  const widths = [360, 390, 768, 1024, 1440, 1920]
  for (const width of widths) {
    await page.setViewportSize({ width, height: 800 })
    await page.goto('/welcome')
    await expect(at(page, 'feature')).toHaveCount(3)
    await expectNoOverflow(page, `welcome, ${width} px`)
    await page.goto('/login')
    await expect(page.getByRole('button', { name: /^Sign in as/ })).toHaveCount(5)
    await expectNoOverflow(page, `login, ${width} px`)
  }
  await signInAs(page, 'Olivia Admin')
  for (const width of widths) {
    await page.setViewportSize({ width, height: 800 })
    for (const colorScheme of ['light', 'dark'] as const) {
      await page.emulateMedia({ colorScheme })
      for (const path of paths) {
        await page.goto(path)
        await expect(at(page, 'page-title')).toBeVisible()
        await expect(page.locator('.n-spin-body')).toHaveCount(0)
        await expect(at(page, 'demo-banner')).toBeInViewport()
        await expectNoOverflow(page, `${path}, ${width} px, ${colorScheme}`)
      }
    }
  }
})

test('the public page and sign-in work from the keyboard', async ({ page }) => {
  await page.goto('/welcome')
  await at(page, 'try-demo').focus()
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/\/login$/)
  const button = page.getByRole('button', { name: 'Sign in as Olivia Admin' })
  for (let i = 0; i < 20 && !(await button.evaluate((el) => el === document.activeElement)); i++)
    await page.keyboard.press('Tab')
  await page.keyboard.press('Enter')
  await expect(at(page, 'page-title')).toHaveText('Dashboard')
})
