import { flushPromises, type VueWrapper } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NDatePicker, NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'

import { api, driverHandlers, id, licence, problem, resetApi } from './driverTestApi'

// Driver licences on the pages (specs/vehicles.md, "Driver licences and their reminder"), against answers shaped as the
// real API's.

const dashboard = {
  complianceCounts: { ok: 0, dueSoon: 0, overdue: 0, unknown: 0 },
  notRoadLegalCount: 0,
  dueByObligation: [],
  next30Days: [],
  driverLicences: null,
}
let todos: unknown[] = []
const server = setupServer(
  ...driverHandlers,
  http.get('/api/dashboard', () => HttpResponse.json(dashboard)),
  http.get('/api/todos', () =>
    HttpResponse.json({ items: todos, total: todos.length, page: 1, pageSize: 20 }),
  ),
  ...handlers,
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
let app: VueWrapper | undefined
afterEach(() => {
  app?.unmount()
  server.resetHandlers()
  resetApi()
  todos = []
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const oscar = { driver: { id: id(1), name: 'Oscar' } }
async function open(role: string, path: string, loaded: string, me = {}) {
  const opened = await openAppAs(role, path, `[data-test="${loaded}"]`, undefined, me)
  app = opened.wrapper
  return opened
}
const admin = (path: string, loaded: string) => open('Organisation Admin', path, loaded)
const find = (name: string) => document.body.querySelector<HTMLElement>(`[data-test="${name}"]`)
const text = (name: string) => find(name)?.textContent?.trim() ?? ''
async function click(name: string) {
  await vi.waitFor(() => expect(find(name)).not.toBeNull())
  find(name)!.click()
  await flushPromises()
}
async function pickDate(value: string | null) {
  await vi.waitFor(() => expect(find('licence-date')).not.toBeNull())
  app!
    .findAllComponents(NDatePicker)
    .find((p) => p.attributes('data-test') === 'licence-date')!
    .vm.$emit('update:formatted-value', value)
  await flushPromises()
}
const select = (name: string) =>
  app!.findAllComponents(NSelect).find((s) => s.attributes('data-test') === name)
const choose = async (name: string, value: string | null) => {
  select(name)!.vm.$emit('update:value', value)
  await flushPromises()
}

describe('the Drivers page', () => {
  it('shows each licence, and filters by its status in the URL', async () => {
    api.drivers[0]!.licence = licence('2026-12-02', 'overdue')
    api.drivers[1]!.licence = licence(null)
    const { wrapper, router } = await admin('/drivers', 'data-table')
    await vi.waitFor(() =>
      expect(wrapper.findAll('[data-test="licence"]').map((l) => l.text())).toEqual([
        'Not given',
        '2 Dec 2026Expired',
      ]),
    )

    await choose('driver-licence-filter', 'overdue')
    await vi.waitFor(() => expect(router.currentRoute.value.query.licenceStatus).toBe('overdue'))
    await vi.waitFor(() =>
      expect(api.queries[api.queries.length - 1]).toMatchObject({ licenceStatus: 'overdue' }),
    )
  })

  it('has no licence column or filter for who may not see licences', async () => {
    const { wrapper } = await admin('/drivers', 'data-table')
    expect(wrapper.text()).not.toContain('Licence expires')
    expect(find('driver-licence-filter')).toBeNull()
  })
})

describe("a driver's page", () => {
  it('changes the date, and clears it', async () => {
    api.drivers[0]!.licence = licence('2027-02-05', 'due_soon')
    await admin(`/drivers/${id(1)}`, 'driver-detail')
    expect(text('licence')).toBe('5 Feb 2027Due soon')

    await click('edit-licence')
    await pickDate('2037-02-05')
    await click('submit')
    await vi.waitFor(() => expect(text('licence')).toBe('5 Feb 2037'))

    await click('edit-licence')
    await pickDate(null)
    await click('submit')
    await vi.waitFor(() => expect(text('licence')).toBe('Not given'))
    const path = `/drivers/${id(1)}/licence`
    expect(api.sent).toEqual([
      { method: 'PUT', path, body: { expiresOn: '2037-02-05', rowVersion: 3 } },
      { method: 'PUT', path, body: { expiresOn: null, rowVersion: 4 } },
    ])
  })

  it("shows someone else's change when the version is stale", async () => {
    api.drivers[0]!.licence = licence('2027-02-05', 'due_soon')
    await admin(`/drivers/${id(1)}`, 'driver-detail')
    await click('edit-licence')
    api.drivers[0] = { ...api.drivers[0]!, licence: licence('2031-01-01'), rowVersion: 8 }
    api.replies.set(
      `/drivers/${id(1)}/licence`,
      problem(409, { type: 'urn:fleetcheck:problem:row-changed' }),
    )
    await pickDate('2037-02-05')
    await click('submit')

    await vi.waitFor(() => expect(text('form-error')).toContain('Someone else changed this'))
    await vi.waitFor(() => expect(text('licence')).toBe('1 Jan 2031'))
    await click('submit')
    await vi.waitFor(() =>
      expect(api.sent[api.sent.length - 1]!.body).toEqual({
        expiresOn: '2031-01-01',
        rowVersion: 8,
      }),
    )
  })

  it('does not assign a vehicle when the licence has expired', async () => {
    api.drivers[0]!.licence = licence('2026-12-02', 'overdue')
    await admin(`/drivers/${id(1)}`, 'driver-detail')
    await click('assign-vehicle')
    await vi.waitFor(() =>
      expect(text('licence-notice')).toContain('The licence expired on 2 Dec 2026'),
    )
    expect((find('submit') as HTMLButtonElement).disabled).toBe(true)
  })
})

describe('assigning a driver to a vehicle', () => {
  it('greys out an expired one with the reason, and warns of one due soon or not given', async () => {
    api.drivers[0]!.licence = licence('2026-12-02', 'overdue')
    api.drivers[1]!.licence = licence('2027-01-05', 'due_soon')
    api.drivers.push({ ...api.drivers[1]!, id: id(4), name: 'Zoe', licence: licence(null) })
    server.use(
      http.get('/api/vehicles/:id', () =>
        HttpResponse.json({
          id: id(503),
          plate: 'KFT303',
          operationalStatus: 'in_service',
          complianceStatus: 'ok',
          reviewStatus: 'none',
          jurisdictionCode: 'NZ',
          use: 'commercial',
          fuelType: 'diesel',
          assignedDrivers: [],
          dueItems: [],
          records: [],
          odometerReadings: [],
          photos: [],
          myAssignmentId: null,
          rowVersion: 1,
        }),
      ),
      http.get('/api/vehicles/:id/log-entries', () =>
        HttpResponse.json({ items: [], total: 0, page: 1, pageSize: 20 }),
      ),
    )
    await admin(`/vehicles/${id(503)}`, 'assign-driver')
    await click('assign-driver')
    await vi.waitFor(() =>
      expect(select('choice')!.props('options')).toEqual([
        { value: id(2), label: 'Jack Wilson', disabled: false },
        { value: id(1), label: 'Mia Tane (licence expired)', disabled: true },
        { value: id(4), label: 'Zoe', disabled: false },
      ]),
    )
    expect(find('licence-notice')).toBeNull()

    await choose('choice', id(2))
    expect(text('licence-notice')).toBe('The licence expires on 5 Jan 2027.')
    expect((find('submit') as HTMLButtonElement).disabled).toBe(false)
    await choose('choice', id(4))
    expect(text('licence-notice')).toContain('No licence date was given')
  })
})

describe('the signed-in driver', () => {
  it('adds the date on Profile', async () => {
    api.myLicence = { ...licence(null), rowVersion: 4 }
    await open('Organisation User', '/profile', 'my-licence', oscar)
    await vi.waitFor(() => expect(text('licence')).toBe('Not given'))
    await click('edit-licence')
    await vi.waitFor(() =>
      expect(document.body.textContent).toContain('The earliest expiry date of the classes'),
    )
    await pickDate('2031-05-06')
    await click('submit')

    await vi.waitFor(() => expect(text('licence')).toBe('6 May 2031'))
    expect(api.sent).toEqual([
      { method: 'PUT', path: '/auth/me/licence', body: { expiresOn: '2031-05-06', rowVersion: 4 } },
    ])
  })

  it('has no card without a driver, also when unlinked since signing in', async () => {
    await open('Organisation User', '/profile', 'profile-account')
    expect(find('my-licence')).toBeNull()
    app!.unmount()

    await open('Organisation User', '/profile', 'profile-account', oscar)
    await vi.waitFor(() => expect(find('my-licence')).toBeNull())
  })

  it.each([
    ['overdue', 'Licence expired: must not drive. Your driver licence expired on 5 Feb 2027.'],
    ['due_soon', 'Your driver licence expires on 5 Feb 2027.'],
  ])('sees a line on the dashboard when it is %s', async (status, line) => {
    api.myLicence = { ...licence('2027-02-05', status), rowVersion: 4 }
    await open('Organisation User', '/', 'dashboard-card-overdue', oscar)
    await vi.waitFor(() => expect(text('my-licence-notice')).toContain(line))
    expect(find('update-my-licence')!.getAttribute('href')).toBe('/profile')
  })

  it('sees no line while it can only be renewed', async () => {
    api.myLicence = { ...licence('2027-05-05', 'renewable'), rowVersion: 4 }
    let asked = false
    server.events.on('response:mocked', ({ request }) => {
      asked ||= request.url.endsWith('/me/licence')
    })
    await open('Organisation User', '/', 'dashboard-card-overdue', oscar)
    await vi.waitFor(() => expect(asked).toBe(true))
    await flushPromises()
    expect(find('my-licence-notice')).toBeNull()
    server.events.removeAllListeners()
  })

  it("closes their own licence's to-do and not a colleague's", async () => {
    const todo = (n: number, isMe: boolean) => ({
      id: id(700 + n),
      title: `Driver licence of ${n} expires on 5 February 2027`,
      source: 'driver_licence',
      priority: 'normal',
      status: 'open',
      dueDate: '2027-02-05',
      vehicle: null,
      driver: { id: id(n), name: `Driver ${n}`, isMe },
      assignee: null,
      completedBy: null,
      completedAt: null,
      rowVersion: 1,
    })
    todos = [todo(1, true), todo(2, false)]
    await open('Organisation User', '/todos', 'data-table', oscar)
    expect(app!.findAll('[data-test="todo-done"]')).toHaveLength(1)
    expect(text('todo-not-yours')).toBe("Another driver's licence")
    expect(app!.text()).toContain('Driver 2')
    expect(find('todo-driver')).toBeNull() // No driver:read, so no link.
    app!.unmount()

    await admin('/todos', 'data-table')
    expect(app!.findAll('[data-test="todo-done"]')).toHaveLength(2)
    expect(find('todo-driver')!.getAttribute('href')).toBe(`/drivers/${id(1)}`)
  })
})
