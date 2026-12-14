import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NInputNumber, NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'
import { today } from '@/shared/utils/dates'

import type { LogEntry } from '../types'

import { entryId, entryList, kft101, logEntry } from './logEntryTestApi'

// The Log card of a vehicle and the Costs and Maintenance pages (specs/maintenance-and-usage.md, "Vehicle log", task 2),
// against answers shaped as the real API's.

let entries: LogEntry[] = []
let asked: string[] = []
let sent: { method: string; path: string; body: unknown }[] = []
let refusal: (() => Response) | undefined
let assignedToMe = true

const write = async (request: Request) => {
  sent.push({
    method: request.method,
    path: new URL(request.url).pathname,
    body: await request.json(),
  })
  return refusal?.()
}
const vehicle = () => ({
  ...kft101,
  make: 'Isuzu',
  model: 'FVR',
  year: 2019,
  jurisdictionCode: 'NZ',
  operationalStatus: 'in_service',
  complianceStatus: 'ok',
  notRoadLegal: false,
  nextDue: null,
  nextDueDistance: null,
  assignedDrivers: [],
  assignedToMe,
  vin: null,
  use: 'commercial',
  gvmKg: 15000,
  fuelType: 'diesel',
  firstRegisteredNz: null,
  firstRegisteredAnywhere: null,
  odometer: null,
  dueItems: [],
  records: [],
  odometerReadings: [],
  myAssignmentId: null,
  nextServiceDate: '2027-03-05',
  nextServiceKm: 120000,
  rowVersion: 7,
})
const server = setupServer(
  http.get('/api/log-entries', ({ request }) => {
    asked.push(new URL(request.url).search)
    return HttpResponse.json(entryList(entries))
  }),
  http.post('/api/log-entries', async ({ request }) => {
    const refused = await write(request)
    if (refused) return refused
    entries = [logEntry({ id: entryId(9), type: 'tolls', amount: 5 }), ...entries]
    return HttpResponse.json(entries[0], { status: 201 })
  }),
  http.put(
    '/api/log-entries/:id',
    async ({ request }) => (await write(request)) ?? HttpResponse.json(entries[0]),
  ),
  http.post('/api/log-entries/:id/remove', async ({ request }) => {
    const refused = await write(request)
    if (refused) return refused
    entries = []
    return new HttpResponse(null, { status: 204 })
  }),
  http.get('/api/vehicles/:id', () => HttpResponse.json(vehicle())),
  http.get('/api/vehicles/:id/assignments', () => HttpResponse.json([])),
  http.get('/api/vehicles', () =>
    HttpResponse.json({ items: [vehicle()], total: 1, page: 1, pageSize: 20 }),
  ),
  ...handlers,
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  entries = []
  asked = []
  sent = []
  refusal = undefined
  assignedToMe = true
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const problem = (status: number, extra: object = {}) =>
  HttpResponse.json(
    { status, title: 'Refused', ...extra },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )
const find = (name: string) => document.body.querySelector<HTMLElement>(`[data-test="${name}"]`)
const all = (name: string) =>
  Array.from(document.body.querySelectorAll<HTMLElement>(`[data-test="${name}"]`))
async function click(name: string) {
  await vi.waitFor(() => expect(find(name)).not.toBeNull())
  find(name)!.click()
  await flushPromises()
}
const shown = (name: string, text: string) =>
  vi.waitFor(() => expect(find(name)?.textContent).toContain(text))
const openVehicle = (permissions?: string[]) =>
  openAppAs(
    'Organisation Admin',
    `/vehicles/${kft101.id}`,
    '[data-test="vehicle-detail"]',
    permissions,
  )
type Wrapper = Awaited<ReturnType<typeof openVehicle>>['wrapper']
// Naive UI's inputs are set through the component: what the user picks ends in its update event.
function choose(wrapper: Wrapper, name: string, value: string | null) {
  wrapper
    .findAllComponents(NSelect)
    .find((c) => c.attributes('data-test') === name)!
    .vm.$emit('update:value', value)
  return flushPromises()
}
function type(wrapper: Wrapper, name: string, value: number) {
  wrapper
    .findAllComponents(NInputNumber)
    .find((c) => c.attributes('data-test') === name)!
    .vm.$emit('update:value', value)
  return flushPromises()
}

describe('the log of a vehicle', () => {
  it('lists the entries with what they say, the total and the next service', async () => {
    entries = [
      logEntry(),
      logEntry({
        id: entryId(2),
        type: 'compliance',
        obligationCode: 'wof',
        litres: null,
        isFullTank: null,
        amount: 70,
        canChange: false,
      }),
      logEntry({
        id: entryId(3),
        type: 'service',
        description: 'Oil and filters',
        litres: null,
        isFullTank: null,
        amount: null,
        nextServiceKm: 120000,
        addedBy: null,
      }),
    ]
    await openVehicle()

    await vi.waitFor(() => expect(all('entry')).toHaveLength(3))
    const [fuel, record, service] = all('entry').map((e) => e.textContent)
    for (const text of ['Fuel', '$90.50', '40.123 L · Full tank', '409,350 km', '10 Dec 2026'])
      expect(fuel).toContain(text)
    expect(fuel).toContain(
      'BP Albany · Paid personally · Added by Oscar User, 12 Dec 2026, 9:05:07 am',
    )
    expect(record).toContain('WoF record')
    expect(service).toContain('Oil and filters')
    expect(service).toContain('Next service 120,000 km')
    expect(service).toContain('Added by System, 12 Dec 2026, 9:05:07 am')
    expect(find('log-total')?.textContent).toContain('$160.50')
    // The record's entry may not be changed by this user, as the API says.
    expect(all('edit-entry')).toHaveLength(2)
    expect(find('next-service')?.textContent).toBe('5 Mar 2027 or at 120,000 km')
    expect(asked[0]).toContain(`vehicleId=${kft101.id}`)
  })

  it('shows the fields of the chosen type, checks them and sends only those', async () => {
    const { wrapper } = await openVehicle()
    await click('add-entry')
    expect(find('entry-date')).toBeNull()
    await click('submit')
    expect(find('type-item')?.textContent).toContain('Required.')

    await choose(wrapper, 'entry-type', 'fuel')
    expect(find('entry-litres')).not.toBeNull()
    expect(find('entry-kwh')).toBeNull()
    await click('submit')
    expect(find('litres-item')?.textContent).toContain('Required.')
    expect(sent).toEqual([])

    await type(wrapper, 'entry-litres', 40)
    await choose(wrapper, 'entry-type', 'tolls')
    await type(wrapper, 'entry-amount', 5)
    await type(wrapper, 'entry-odometerKm', 409_400)
    const readings = asked.length
    await click('submit')

    await vi.waitFor(() => expect(all('entry')).toHaveLength(1))
    expect(asked.length).toBeGreaterThan(readings)
    expect(sent).toEqual([
      {
        method: 'POST',
        path: '/api/log-entries',
        body: {
          vehicleId: kft101.id,
          type: 'tolls',
          date: today(),
          amount: 5,
          gstAmount: null,
          supplier: null,
          odometerKm: 409_400,
          paymentMethod: 'company',
          notes: null,
        },
      },
    ])
  })

  it("shows the API's refusal under its field, and keeps the form open", async () => {
    const { wrapper } = await openVehicle()
    await click('add-entry')
    await choose(wrapper, 'entry-type', 'tolls')
    await type(wrapper, 'entry-amount', 5)
    refusal = () => problem(400, { errors: { odometerKm: ['Lower than the latest reading.'] } })
    await click('submit')

    await shown('odometerKm-item', 'Lower than the latest reading.')
    expect(find('entry-type')).not.toBeNull()
    expect(find('submit')!.hasAttribute('disabled')).toBe(false)
  })

  it('changes an entry with the version read, and says when it changed meanwhile', async () => {
    entries = [logEntry()]
    const { wrapper } = await openVehicle()
    await click('edit-entry')
    await type(wrapper, 'entry-amount', 95)
    refusal = () => problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    const before = asked.length
    await click('submit')

    await shown('form-error', 'Someone else changed this entry')
    await vi.waitFor(() => expect(asked.length).toBeGreaterThan(before))
    expect(sent[0]).toMatchObject({
      method: 'PUT',
      path: `/api/log-entries/${entryId(1)}`,
      body: { amount: 95, litres: 40.123, isFullTank: true, rowVersion: 5 },
    })
    expect(sent[0]!.body).not.toHaveProperty('type')
  })

  it('removes an entry after asking', async () => {
    entries = [logEntry()]
    await openVehicle()
    await click('remove-entry')
    expect(find('remove-text')?.textContent).toContain('“Fuel” of 10 Dec 2026 for KFT101')
    expect(sent).toEqual([])
    await click('remove-confirm')

    await vi.waitFor(() => expect(find('no-entries')).not.toBeNull())
    expect(sent).toEqual([
      {
        method: 'POST',
        path: `/api/log-entries/${entryId(1)}/remove`,
        body: { rowVersion: 5 },
      },
    ])
  })

  it.each([
    [['vehicle:read'], true, false, false],
    [['vehicle:read', 'cost:read'], true, true, false],
    [['vehicle:read', 'cost:read', 'cost:write'], true, true, true],
    [['vehicle:read', 'cost:read', 'cost:write'], false, true, false],
    [['vehicle:read', 'cost:read', 'cost:write', 'vehicle:write'], false, true, true],
  ])('with %j, assigned %s: card %s, button %s', async (permissions, mine, card, button) => {
    assignedToMe = mine
    await openVehicle(permissions)

    expect(find('vehicle-log') !== null).toBe(card)
    expect(find('add-entry') !== null).toBe(button)
    expect(asked.length > 0).toBe(card)
  })

  it('offers only the types the user may write', async () => {
    const { wrapper } = await openVehicle(['vehicle:read', 'maintenance:read', 'maintenance:write'])
    await click('add-entry')

    const select = wrapper
      .findAllComponents(NSelect)
      .find((c) => c.attributes('data-test') === 'entry-type')!
    expect(select.props('options')!.map((o) => o.value)).toEqual(['service', 'repair', 'tyres'])
  })
})

describe('the Costs and Maintenance pages', () => {
  it('list the entries of every vehicle with the total, and filter in the URL', async () => {
    entries = [logEntry()]
    const { wrapper, router } = await openAppAs(
      'Organisation Admin',
      '/costs?type=fuel',
      '[data-test="data-table"]',
    )

    expect(find('page-title')?.textContent).toBe('Costs')
    expect(find('log-total')?.textContent).toContain('$90.50')
    expect(find('data-table')?.textContent).toContain('KFT101')
    expect(asked[0]).toContain('menu=costs')
    expect(asked[0]).toContain('type=fuel')
    expect(asked[0]).toContain('sort=-date')

    await choose(wrapper, 'filter-payment', 'personal')
    await vi.waitFor(() => expect(router.currentRoute.value.query.paymentMethod).toBe('personal'))
    await vi.waitFor(() => expect(asked[asked.length - 1]).toContain('paymentMethod=personal'))

    await click('remove-entry')
    await click('remove-confirm')
    await vi.waitFor(() => expect(find('empty-title')?.textContent).toBe('No entries match.'))
  })

  it('go back a page when the last entry of the last one is removed', async () => {
    entries = [logEntry()]
    let removed = false
    server.use(
      http.get('/api/log-entries', ({ request }) => {
        const page = new URL(request.url).searchParams.get('page')
        return HttpResponse.json(
          entryList(page === '2' && removed ? [] : entries, removed ? 20 : 21),
        )
      }),
      http.post('/api/log-entries/:id/remove', () => {
        removed = true
        return new HttpResponse(null, { status: 204 })
      }),
    )
    const { router } = await openAppAs(
      'Organisation Admin',
      '/costs?page=2',
      '[data-test="data-table"]',
    )

    await click('remove-entry')
    await click('remove-confirm')

    await vi.waitFor(() => expect(router.currentRoute.value.query.page).toBeUndefined())
    await vi.waitFor(() => expect(find('data-table')?.textContent).toContain('KFT101'))
  })

  it('name the vehicle a shared address filters by', async () => {
    entries = [logEntry()]
    await openAppAs(
      'Organisation Admin',
      `/maintenance?vehicleId=${kft101.id}`,
      '[data-test="data-table"]',
    )

    await shown('filter-vehicle', 'KFT101')
    expect(asked[0]).toContain('menu=maintenance')
    expect(asked[0]).toContain(`vehicleId=${kft101.id}`)
  })
})
