import { flushPromises, type VueWrapper } from '@vue/test-utils'
import { setupServer } from 'msw/node'
import { NDatePicker, NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'
import { today } from '@/shared/utils/dates'

import { api, driverHandlers, id, problem, resetApi } from './driverTestApi'

// The Drivers page and a driver's page (specs/vehicles.md, "Drivers and assignments") against answers shaped as the
// real API's. Each test starts the whole app, which the first one also loads: a time limit, not a wait.
vi.setConfig({ testTimeout: 20_000 })

const server = setupServer(...driverHandlers, ...handlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  resetApi()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const listLoaded = '[data-test="data-table"], [data-test="data-cards"], [data-test="empty-state"]'
const openList = (path = '/drivers', permissions?: string[]) =>
  openAppAs('Organisation Admin', path, listLoaded, permissions)
const openDriver = (n = 1, permissions?: string[]) =>
  openAppAs(
    'Organisation Admin',
    `/drivers/${id(n)}`,
    '[data-test="driver-detail"], [data-test="empty-state"]',
    permissions,
  )

// Drawers and dialogs are teleported to the body.
const find = (selector: string) => document.body.querySelector<HTMLElement>(selector)
const has = (name: string) => find(`[data-test="${name}"]`) !== null
const text = (name: string) => find(`[data-test="${name}"]`)?.textContent?.trim() ?? ''
async function click(name: string) {
  const element = find(`[data-test="${name}"]`)
  if (!element) throw new Error(`no ${name}`)
  element.click()
  await flushPromises()
}
async function typeName(value: string) {
  const input = find('[data-test="driver-name"] input') as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input'))
  await flushPromises()
}
function select(wrapper: VueWrapper, name: string) {
  const found = wrapper.findAllComponents(NSelect).find((s) => s.attributes('data-test') === name)
  if (!found) throw new Error(`no ${name}`)
  return found
}
/** Chooses an option once the API's answer has it, as the user would. */
async function choose(wrapper: VueWrapper, name: string, value: string | null) {
  if (value)
    await vi.waitFor(() =>
      expect(select(wrapper, name).props('options')).toContainEqual(
        expect.objectContaining({ value }),
      ),
    )
  select(wrapper, name).vm.$emit('update:value', value)
  await flushPromises()
}
const sent = (count: number) =>
  vi.waitFor(() => {
    expect(api.sent).toHaveLength(count)
  })

describe('the Drivers page', () => {
  it('lists the active drivers with their vehicles and user, each name a link', async () => {
    const { wrapper } = await openList()

    expect(
      wrapper.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text())),
    ).toEqual([
      ['Jack Wilson', '0', 'Does not sign in'],
      ['Mia Tane', '1', 'Oscar User'],
    ])
    expect(wrapper.find('[data-test="driver-link"]').attributes('href')).toBe(`/drivers/${id(2)}`)
  })

  it('reads search and status from the URL, and goes back to the active ones', async () => {
    const { wrapper, router } = await openList('/drivers?status=archived&search=dana')
    expect(wrapper.find('tbody').text()).toContain('Dana Former')
    expect(api.queries[0]).toMatchObject({ status: 'archived', search: 'dana', sort: 'name' })

    select(wrapper, 'driver-status').vm.$emit('update:value', 'active')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ search: 'dana' }))
    await vi.waitFor(() => expect(has('empty-state')).toBe(true))
  })

  it('adds a driver with a linked user, trimmed', async () => {
    const { wrapper } = await openList()
    await click('add-driver')
    await typeName('  Ruby Singh ')
    await choose(wrapper, 'driver-user', id(102))
    await click('submit')
    await sent(2)

    expect(api.sent).toEqual([
      { method: 'POST', path: '/drivers', body: { name: 'Ruby Singh' } },
      { method: 'PUT', path: `/drivers/${id(9)}/user`, body: { userId: id(102), rowVersion: 1 } },
    ])
    await vi.waitFor(() => expect(wrapper.find('tbody').text()).toContain('Ruby Singh'))
  })

  it('does not add the driver twice when linking the user is refused', async () => {
    api.replies.set(
      `/drivers/${id(9)}/user`,
      problem(400, { errors: { userId: ['This user is already linked to another driver.'] } }),
    )
    const { wrapper } = await openList()
    await click('add-driver')
    await typeName('Ruby Singh')
    await choose(wrapper, 'driver-user', id(102))
    await click('submit')
    await vi.waitFor(() =>
      expect(text('userId-item')).toContain('This user is already linked to another driver.'),
    )

    await choose(wrapper, 'driver-user', null)
    await click('submit')
    await flushPromises()
    expect(api.sent.filter((s) => s.path === '/drivers')).toHaveLength(1)
  })

  it('checks the name before sending', async () => {
    await openList()
    await click('add-driver')
    await typeName('   ')
    await click('submit')
    expect(text('name-item')).toContain('Required.')
    await typeName('x'.repeat(101))
    await click('submit')
    expect(text('name-item')).toContain('At most 100 characters.')
    expect(api.sent).toEqual([])
  })

  it('offers adding only with driver:write, and the user only with user:write', async () => {
    const reader = await openList('/drivers', ['driver:read'])
    expect((find('[data-test="add-driver"]') as HTMLElement).style.display).toBe('none')
    reader.wrapper.unmount()

    await openList('/drivers', ['driver:read', 'driver:write', 'user:read'])
    await click('add-driver')
    expect(has('driver-name')).toBe(true)
    expect(has('driver-user')).toBe(false)
  })

  it('shows cards at 360 px', async () => {
    setViewport(360)
    const { wrapper } = await openList()
    expect(wrapper.find('[data-test="data-cards"]').text()).toContain('Mia Tane')
  })
})

describe("a driver's page", () => {
  it('shows the linked user and the vehicles, current first, with End on the current one', async () => {
    const { wrapper } = await openDriver()

    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Mia Tane')
    expect(text('linked-user')).toBe('Oscar User')
    const items = wrapper.findAll('[data-test="assignment"]')
    expect(items.map((i) => i.text())).toEqual([
      expect.stringContaining('KFT101'),
      expect.stringContaining('KFT202'),
    ])
    expect(items.map((i) => i.find('[data-test="end-assignment"]').exists())).toEqual([true, false])
  })

  it('says a driver was not found', async () => {
    await openDriver(77)
    expect(text('empty-title')).toBe('Driver not found')
  })

  it('renames the driver, and unlinks the user, with the row version read', async () => {
    const { wrapper } = await openDriver()
    await click('edit-driver')
    await typeName('Mia Tane-Smith')
    await choose(wrapper, 'driver-user', null)
    await click('submit')
    await sent(2)

    expect(api.sent.map((s) => s.body)).toEqual([
      { name: 'Mia Tane-Smith', rowVersion: 3 },
      { userId: null, rowVersion: 4 },
    ])
    await vi.waitFor(() => expect(text('linked-user')).toBe('Does not sign in'))
    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Mia Tane-Smith')
  })

  it('keeps the linked user when only the name changes', async () => {
    const { wrapper } = await openDriver()
    await click('edit-driver')
    await typeName('Mia T')
    await click('submit')
    await vi.waitFor(() => expect(wrapper.find('[data-test="page-title"]').text()).toBe('Mia T'))
    expect(api.sent).toHaveLength(1)
  })

  it("shows someone else's change, and then sends the current version", async () => {
    await openDriver()
    api.drivers[0] = { ...api.drivers[0]!, name: 'Changed elsewhere', rowVersion: 8 }
    api.replies.set(
      `/drivers/${id(1)}`,
      problem(409, { type: 'urn:fleetcheck:problem:row-changed' }),
    )
    await click('edit-driver')
    await typeName('Mia T')
    await click('submit')
    await vi.waitFor(() => expect(text('form-error')).toContain('Someone else changed this'))
    await vi.waitFor(() =>
      expect((find('[data-test="driver-name"] input') as HTMLInputElement).value).toBe(
        'Changed elsewhere',
      ),
    )

    await typeName('Mia T')
    await click('submit')
    await sent(2)
    expect(api.sent[1]!.body).toEqual({ name: 'Mia T', rowVersion: 8 })
  })

  it('assigns a vehicle from today, as the API counts it, and shows it', async () => {
    const { wrapper } = await openDriver()
    await click('assign-vehicle')
    await click('submit')
    expect(text('choice-item')).toContain('Required.')
    await choose(wrapper, 'choice', id(503))
    await click('submit')
    await sent(1)

    expect(api.sent[0]!.body).toEqual({
      vehicleId: id(503),
      driverId: id(1),
      startDate: null,
    })
    await vi.waitFor(() => expect(text('assignments')).toContain('KFT303'))
  })

  it.each([
    [{ type: 'urn:fleetcheck:problem:already-assigned' }, 409, 'This driver already has'],
    [{ errors: { driverId: ['The driver is archived.'] } }, 400, 'The driver is archived.'],
  ])('says why an assignment is refused: %j', async (body, status, message) => {
    const { wrapper } = await openDriver()
    api.replies.set('/vehicle-assignments', problem(status, body))
    await click('assign-vehicle')
    await choose(wrapper, 'choice', id(503))
    await click('submit')
    await vi.waitFor(() => expect(text('form-error')).toContain(message))
  })

  it('ends an assignment on the chosen day', async () => {
    const { wrapper } = await openDriver()
    await click('end-assignment')
    expect(text('end-text')).toContain('Mia Tane will no longer have KFT101.')
    const picker = wrapper.findAllComponents(NDatePicker)[0]!
    expect(picker.props('formattedValue')).toBe(today())
    picker.vm.$emit('update:formattedValue', '2026-12-01')
    await click('end-confirm')
    await sent(1)

    expect(api.sent[0]).toEqual({
      method: 'POST',
      path: `/vehicle-assignments/${id(201)}/end`,
      body: { endDate: '2026-12-01' },
    })
    await vi.waitFor(() => expect(has('end-assignment')).toBe(false))
  })

  it('sends a chosen start date, and offers no day after today', async () => {
    const { wrapper } = await openDriver()
    await click('assign-vehicle')
    await choose(wrapper, 'choice', id(503))
    const picker = wrapper.findAllComponents(NDatePicker)[0]!
    const isDisabled = picker.props('isDateDisabled') as (day: number) => boolean
    const [year, month, day] = today().split('-').map(Number) as [number, number, number]
    expect(isDisabled(new Date(year, month - 1, day).getTime())).toBe(false)
    expect(isDisabled(new Date(year, month - 1, day + 1).getTime())).toBe(true)
    picker.vm.$emit('update:formattedValue', '2026-12-01')
    await click('submit')
    await sent(1)
    expect(api.sent[0]!.body.startDate).toBe('2026-12-01')
  })

  it.each([
    [
      400,
      { errors: { endDate: ['The end date is before the start date.'] } },
      'endDate-item',
      'The end date is before',
    ],
    [409, { type: 'urn:fleetcheck:problem:row-changed' }, 'end-error', 'Someone else changed this'],
  ])('says why ending is refused (%i), and stays open', async (status, body, place, message) => {
    await openDriver()
    api.replies.set(`/vehicle-assignments/${id(201)}/end`, problem(status, body))
    await click('end-assignment')
    await click('end-confirm')
    await vi.waitFor(() => expect(text(place)).toContain(message))
    expect(api.sent[0]!.body).toEqual({ endDate: null })
  })

  it.each([
    ['edit-driver', 'submit'],
    ['assign-vehicle', 'submit'],
    ['end-assignment', 'end-confirm'],
    ['archive-driver', 'archive-confirm'],
  ])('disables the button of %s while saving', async (open, button) => {
    let release = () => {}
    api.hold = new Promise((resolve) => (release = resolve))
    const { wrapper } = await openDriver()
    await click(open)
    if (open === 'edit-driver') await typeName('Mia T')
    if (open === 'assign-vehicle') await choose(wrapper, 'choice', id(503))
    const element = find(`[data-test="${button}"]`) as HTMLButtonElement
    expect(element.disabled).toBe(false)
    await click(button)
    expect(element.disabled).toBe(true)

    release()
    // Enabled again, or gone with its dialog.
    await vi.waitFor(() => expect(element.isConnected && element.disabled).toBe(false))
    expect(api.sent).toHaveLength(1)
  })

  it('archives after a confirmation, then offers only restoring', async () => {
    await openDriver(2)
    await click('archive-driver')
    expect(api.sent).toEqual([])
    await click('archive-confirm')
    await vi.waitFor(() => expect(text('driver-status-tag')).toBe('Archived'))
    expect(has('assign-vehicle')).toBe(false)
    expect(has('archive-driver')).toBe(false)

    await click('restore-driver')
    await vi.waitFor(() => expect(text('driver-status-tag')).toBe('Active'))
    expect(api.sent.map((s) => [s.path, s.body])).toEqual([
      [`/drivers/${id(2)}/archive`, { rowVersion: 3 }],
      [`/drivers/${id(2)}/restore`, { rowVersion: 4 }],
    ])
  })

  it('shows a reader no writes', async () => {
    await openDriver(1, ['driver:read', 'vehicle:read'])
    expect((find('[data-test="driver-actions"]') as HTMLElement).style.display).toBe('none')
    expect(has('assign-vehicle')).toBe(false)
    expect(has('end-assignment')).toBe(false)
  })
})
