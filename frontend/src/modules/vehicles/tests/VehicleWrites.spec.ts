import { flushPromises, type VueWrapper } from '@vue/test-utils'
import { http, HttpResponse, delay } from 'msw'
import { setupServer } from 'msw/node'
import { NDatePicker, NDropdown, NInputNumber, NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'
import type { Component } from 'vue'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { emptyLog } from '@/shared/testing/emptyLog'
import { resetMedia } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'
import { today } from '@/shared/utils/dates'

import { openAs, openAsOrgAdmin, summary, vehicle, vehicleId } from './vehicleTestApp'

// Each test starts the whole app and fills a form of many Naive UI inputs; the file's first test also loads
// them, which in the full parallel run takes longer than Vitest's 5 s default. A time limit, not a wait.
vi.setConfig({ testTimeout: 15_000 })

// The writes of specs/vehicles.md, Demo v1, part 2, through the pages, against MSW answers shaped as the
// real API's (docs/frontend.md, Tests). Each test records what was sent.
// A valid 17-character VIN, so the edit form's own rules pass (the shared fixture's is for display only).
const writable = () => vehicle({ vin: 'JALFVR34L70000012' })
let current = writable()
let sent: { method: string; path: string; body: unknown }[] = []
let reply: ((path: string) => Response | undefined) | undefined

const record = async (request: Request, path: string) => {
  sent.push({ method: request.method, path, body: await request.json() })
  return reply?.(path)
}
const server = setupServer(
  emptyLog,
  ...handlers,
  http.get('/api/vehicles', () =>
    HttpResponse.json({ items: [summary()], total: 1, page: 1, pageSize: 20 }),
  ),
  http.get('/api/vehicles/:id/assignments', () => HttpResponse.json([])),
  http.get('/api/vehicles/:id', () => HttpResponse.json(current)),
  http.post('/api/vehicles', async ({ request }) => {
    const answer = await record(request, '/api/vehicles')
    if (answer) return answer
    current = vehicle({
      id: '01937000-0000-7000-8000-000000000009',
      plate: 'NEW1',
      records: [],
      odometerReadings: [],
      odometer: null,
    })
    return HttpResponse.json(current, { status: 201 })
  }),
  http.put('/api/vehicles/:id', async ({ request }) => {
    const answer = await record(request, 'put')
    if (answer) return answer
    current = {
      ...current,
      ...(sent[sent.length - 1]!.body as Record<string, unknown>),
      rowVersion: 8,
    } as typeof current
    return HttpResponse.json(current)
  }),
  http.post('/api/vehicles/:id/records/:recordId/cost', async ({ request, params }) => {
    const answer = await record(request, `records/${String(params.recordId)}/cost`)
    if (answer) return answer
    const { amount } = sent[sent.length - 1]!.body as { amount: number }
    current = {
      ...current,
      records: current.records.map((r) =>
        r.id === params.recordId ? { ...r, amount, currency: 'NZD', canAddCost: false } : r,
      ),
    }
    return HttpResponse.json(current, { status: 201 })
  }),
  http.post('/api/vehicles/:id/:write', async ({ request, params }) => {
    const answer = await record(request, String(params.write))
    if (answer) return answer
    const body = sent[sent.length - 1]!.body as Record<string, unknown>
    if (params.write === 'status')
      current = { ...current, operationalStatus: String(body.operationalStatus), rowVersion: 8 }
    if (params.write === 'records')
      current = {
        ...current,
        records: [
          { ...(body as (typeof current.records)[number]), id: 'c9', addedBy: null },
          ...current.records,
        ],
      }
    if (params.write === 'odometer-readings') {
      const reading = {
        id: 'r9',
        readingKm: Number(body.readingKm),
        source: 'manual',
        recordedAt: '2026-12-11T01:00:00Z',
        addedBy: null,
      }
      current = {
        ...current,
        odometer: reading,
        odometerReadings: [reading, ...current.odometerReadings],
      }
    }
    return HttpResponse.json(current, { status: params.write === 'status' ? 200 : 201 })
  }),
)
// Writes answered so far in this test. A test that sends waits for its answers (`settle`) before checking,
// since on a slower machine the request is still on its way when the click's promises have run; a late
// request would also land in the next test's `sent`.
let writesAnswered = 0
server.events.on('response:mocked', ({ request }) => {
  if (request.method !== 'GET') writesAnswered++
})
async function settle(writes: number) {
  await vi.waitFor(() => expect(writesAnswered).toBe(writes))
  await flushPromises()
}
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  current = writable()
  sent = []
  writesAnswered = 0
  reply = undefined
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const detailLoaded = '[data-test="vehicle-detail"]'
const listLoaded = '[data-test="data-table"], [data-test="empty-state"]'

const problem = (status: number, extra: object = {}) =>
  HttpResponse.json(
    { status, title: 'Refused', ...extra },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )
const fieldProblem = (field: string, message: string) =>
  problem(400, { errors: { [field]: [message] } })

// Drawers are teleported to <body>, outside the wrapper.
const inBody = (selector: string) => document.body.querySelector<HTMLElement>(selector)
const feedback = (field: string) =>
  inBody(`[data-test="${field}-item"] .n-form-item-feedback-wrapper`)?.textContent?.trim() ?? ''

async function type(name: string, value: string) {
  const input = inBody(
    `[data-test="${name}"] input, [data-test="${name}"] textarea`,
  ) as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input'))
  input.dispatchEvent(new Event('blur'))
  await flushPromises()
}

/** Sets a Naive UI select, number or date input by its data-test, as the user choosing a value would. */
async function choose(
  wrapper: VueWrapper,
  type: Component,
  name: string,
  event: string,
  value: unknown,
) {
  const inputs = wrapper.findAllComponents(type as never) as unknown as VueWrapper[]
  const input = inputs.find((c) => c.attributes('data-test') === name)
  if (!input) throw new Error(`no ${name}`)
  input.vm.$emit(event, value)
  await flushPromises()
}
const select = (w: VueWrapper, name: string, value: string) =>
  choose(w, NSelect, name, 'update:value', value)
const number = (w: VueWrapper, name: string, value: number | null) =>
  choose(w, NInputNumber, name, 'update:value', value)
/** The status dropdown (the header has dropdowns of its own, such as the theme menu). */
const statusMenu = (w: VueWrapper) =>
  w
    .findAllComponents(NDropdown)
    .find((d) => (d.props('options') as { key: string }[]).some((o) => o.key === 'archived'))!
const date = (w: VueWrapper, name: string, value: string | null) =>
  choose(w, NDatePicker, name, 'update:formatted-value', value)

async function click(selector: string, wrapper?: VueWrapper) {
  const element = wrapper ? wrapper.find(selector).element : inBody(selector)
  ;(element as HTMLElement).click()
  await flushPromises()
}

async function fillVehicle(w: VueWrapper) {
  await type('plate', ' new1 ')
  await type('make', 'Toyota')
  await type('model', 'Hiace')
  await number(w, 'year', 2023)
  await number(w, 'gvm', 3300)
  await select(w, 'use', 'commercial')
  await select(w, 'fuel', 'diesel')
}

describe('adding a vehicle (specs/vehicles.md, Demo v1, part 2)', () => {
  it('sends the trimmed facts, a blank VIN as none, and opens the new vehicle', async () => {
    const { wrapper, router } = await openAsOrgAdmin('/vehicles', listLoaded)
    await click('[data-test="add-vehicle"]', wrapper)
    await fillVehicle(wrapper)
    await date(wrapper, 'first-registered-nz', '2023-02-01')
    await select(wrapper, 'start-status', 'off_road')
    await click('[data-test="submit"]')
    await settle(1)

    expect(sent).toEqual([
      {
        method: 'POST',
        path: '/api/vehicles',
        body: {
          plate: 'new1',
          vin: null,
          make: 'Toyota',
          model: 'Hiace',
          year: 2023,
          jurisdictionCode: 'NZ',
          use: 'commercial',
          gvmKg: 3300,
          fuelType: 'diesel',
          firstRegisteredNz: '2023-02-01',
          firstRegisteredAnywhere: null,
          operationalStatus: 'off_road',
        },
      },
    ])
    // The vehicle page is loaded on demand, and the route changes only once it has loaded: the first time in a
    // full parallel run that takes over waitFor's default second. It still ends as soon as the route has changed.
    await vi.waitFor(
      () =>
        expect(router.currentRoute.value.params.vehicleId).toBe(
          '01937000-0000-7000-8000-000000000009',
        ),
      { timeout: 10_000 },
    )
  })

  it('checks the same rules as the API before sending anything', async () => {
    const { wrapper } = await openAsOrgAdmin('/vehicles', listLoaded)
    await click('[data-test="add-vehicle"]', wrapper)
    await type('plate', 'ABCDEFGHIJK')
    await type('vin', 'SHORT')
    await number(wrapper, 'year', Number(today().slice(0, 4)) + 2)
    await number(wrapper, 'gvm', 100_001)
    await click('[data-test="submit"]')

    expect(sent).toEqual([])
    expect(feedback('plate')).toBe('At most 10 characters.')
    expect(feedback('vin')).toBe('A VIN has 17 characters, or leave it empty.')
    expect(feedback('make')).toBe('Required.')
    expect(feedback('year')).toBe(`A whole number from 1900 to ${Number(today().slice(0, 4)) + 1}.`)
    expect(feedback('gvmKg')).toBe('A whole number from 1 to 100000.')
    expect(feedback('use')).toBe('Required.')
  })

  it("shows the server's field errors under their inputs, and keeps the drawer open", async () => {
    reply = () =>
      fieldProblem('plate', 'This plate is already used by another vehicle of the organisation.')
    const { wrapper } = await openAsOrgAdmin('/vehicles', listLoaded)
    await click('[data-test="add-vehicle"]', wrapper)
    await fillVehicle(wrapper)
    await click('[data-test="submit"]')
    await settle(1)

    await vi.waitFor(() =>
      expect(feedback('plate')).toBe(
        'This plate is already used by another vehicle of the organisation.',
      ),
    )
    expect(inBody('[data-test="submit"]')).not.toBeNull()
  })

  it('disables the submit button while saving', async () => {
    reply = () => undefined
    server.use(
      http.post('/api/vehicles', async () => {
        await delay('infinite')
        return HttpResponse.json({})
      }),
    )
    const { wrapper } = await openAsOrgAdmin('/vehicles', listLoaded)
    await click('[data-test="add-vehicle"]', wrapper)
    await fillVehicle(wrapper)
    inBody('[data-test="submit"]')!.click()
    await flushPromises()

    expect((inBody('[data-test="submit"]') as HTMLButtonElement).disabled).toBe(true)
  })

  it('is not offered to an Org User, who cannot write vehicles', async () => {
    const { wrapper } = await openAs('Organisation User', '/vehicles', listLoaded)
    expect((wrapper.find('[data-test="add-vehicle"]').element as HTMLElement).style.display).toBe(
      'none',
    )
  })
})

describe('editing a vehicle and its status', () => {
  // specs/vehicles.md, "Drivers and assignments": with vehicle:write on any vehicle, without it only on the user's own.
  it.each([
    [['vehicle:read', 'vehicle:write'], true, ['edit-vehicle', 'status-menu']],
    [
      ['vehicle:read', 'vehicle:write', 'vehicle_record:write'],
      false,
      ['edit-vehicle', 'add-record', 'add-reading', 'status-menu'],
    ],
    [['vehicle:read', 'vehicle_record:write'], true, ['add-record', 'add-reading']],
    [['vehicle:read', 'vehicle_record:write'], false, []],
    [['vehicle:read'], true, []],
  ])(
    'offers %j, with the vehicle assigned to the user %s: %j',
    async (codes, assigned, offered) => {
      current = { ...writable(), assignedToMe: assigned }
      const { wrapper } = await openAppAs(
        'Organisation User',
        `/vehicles/${vehicleId}`,
        detailLoaded,
        codes,
      )
      const buttons = ['edit-vehicle', 'add-record', 'add-reading', 'status-menu']
      expect(buttons.filter((b) => wrapper.find(`[data-test="${b}"]`).exists())).toEqual(offered)
    },
  )

  it('sends the facts with the row version read, and shows the saved vehicle', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="edit-vehicle"]', wrapper)
    expect((inBody('[data-test="plate"] input') as HTMLInputElement).value).toBe('KFT101')
    await type('model', ' FVR 1000 ')
    await click('[data-test="submit"]')
    await settle(1)

    expect(sent).toHaveLength(1)
    expect(sent[0]).toMatchObject({
      method: 'PUT',
      body: { plate: 'KFT101', model: 'FVR 1000', rowVersion: 7 },
    })
    expect(sent[0]!.body).not.toHaveProperty('operationalStatus')
    await vi.waitFor(() => expect(wrapper.text()).toContain('Isuzu FVR 1000 (2019)'))
  })

  it('says the vehicle changed when the row version is stale, and reads it again', async () => {
    reply = () => problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    current = vehicle({ vin: 'JALFVR34L70000012', model: 'Changed elsewhere', rowVersion: 9 })
    await click('[data-test="edit-vehicle"]', wrapper)
    await click('[data-test="submit"]')
    await settle(1)

    await vi.waitFor(() =>
      expect(inBody('[data-test="form-error"]')?.textContent).toContain(
        'Someone else changed this vehicle',
      ),
    )
    await vi.waitFor(() => expect(wrapper.text()).toContain('Isuzu Changed elsewhere (2019)'))
  })

  it('changes the operational status with the row version read', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    statusMenu(wrapper).vm.$emit('select', 'off_road')
    await settle(1)

    expect(sent).toEqual([
      { method: 'POST', path: 'status', body: { operationalStatus: 'off_road', rowVersion: 7 } },
    ])
    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="vehicle-tags"]').text()).toContain('Off road'),
    )
  })

  it('disables returning to service, and says why, while the vehicle is not road legal', async () => {
    current = vehicle({
      vin: 'JALFVR34L70000012',
      operationalStatus: 'off_road',
      notRoadLegal: true,
    })
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)

    const options = statusMenu(wrapper).props('options') as {
      key: string
      disabled: boolean
    }[]
    expect(options.map((o) => [o.key, o.disabled])).toEqual([
      ['in_service', true],
      ['archived', false],
    ])
    expect(wrapper.find('[data-test="status-hint"]').text()).toBe(
      'It cannot return to service while a registration, WoF or CoF is overdue.',
    )
  })

  it('shows no write buttons to an Org User on a vehicle that is not theirs', async () => {
    const { wrapper } = await openAs('Organisation User', `/vehicles/${vehicleId}`, detailLoaded)
    expect(wrapper.find('[data-test="vehicle-actions"]').exists()).toBe(false)
  })
})

describe('adding records and readings', () => {
  it('adds a WoF record, which shows at the top of the history', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-record"]', wrapper)
    await select(wrapper, 'obligation', 'wof')
    await date(wrapper, 'issued-on', '2026-12-10')
    await date(wrapper, 'expiry', '2027-06-10')
    await type('certificate', ' W-1 ')
    await click('[data-test="submit"]')
    await settle(1)

    expect(sent).toEqual([
      {
        method: 'POST',
        path: 'records',
        body: {
          obligationCode: 'wof',
          issuedOn: '2026-12-10',
          expiryDate: '2027-06-10',
          endOdometerKm: null,
          certificateNumber: 'W-1',
          notes: null,
          result: 'passed',
          failureReason: null,
          placeName: null,
          placeAddress: null,
          odometerKm: null,
          amount: null,
          gstAmount: null,
          paymentMethod: null,
        },
      },
    ])
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="record"]')).toHaveLength(3))
    const records = wrapper.findAll('[data-test="record"]')
    expect(records[0]!.text()).toContain('WoF')
    expect(records[0]!.text()).toContain('W-1')
  })

  it('sends what the record cost, with its GST and who paid', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-record"]', wrapper)
    await select(wrapper, 'obligation', 'wof')
    await date(wrapper, 'issued-on', '2999-12-10')
    await date(wrapper, 'expiry', '2999-12-31')
    expect(inBody('[data-test="record-gst-input"]')).toBeNull()
    await number(wrapper, 'record-amount-input', 79.5)
    await number(wrapper, 'record-gst-input', 80)
    await click('[data-test="submit"]')
    expect(feedback('issuedOn')).toContain('today or earlier')
    expect(feedback('gstAmount')).toBe('From 0 to the amount, with at most 2 decimals.')
    expect(sent).toEqual([])

    await date(wrapper, 'issued-on', '2026-12-10')
    await number(wrapper, 'record-gst-input', 10.37)
    await click('[data-test="submit"]')
    await settle(1)
    expect(sent[0]!.body).toMatchObject({
      amount: 79.5,
      gstAmount: 10.37,
      paymentMethod: 'company',
    })
  })

  it('adds the cost of a record that has none, and reads the log again', async () => {
    const [cof, ruc] = vehicle().records
    current = vehicle({ records: [{ ...cof!, canAddCost: true }, ruc!] })
    let logReads = 0
    server.events.on('request:start', ({ request }) => {
      if (new URL(request.url).pathname === '/api/log-entries') logReads++
    })
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    expect(wrapper.findAll('[data-test="add-cost"]')).toHaveLength(1) // The API says for which.
    await vi.waitFor(() => expect(logReads).toBe(1))

    await click('[data-test="add-cost"]', wrapper)
    expect(document.body.textContent).toContain('Add the cost of the CoF record of 2 Jun 2026')
    await click('[data-test="submit"]')
    expect(feedback('amount')).toBe('Required.')
    expect(sent).toEqual([])
    await number(wrapper, 'record-amount-input', 189.5)
    await click('[data-test="submit"]')
    await settle(1)

    expect(sent).toEqual([
      {
        method: 'POST',
        path: 'records/c1/cost',
        body: { amount: 189.5, gstAmount: null, paymentMethod: 'company' },
      },
    ])
    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="record-amount"]').text()).toBe('Cost $189.50'),
    )
    expect(wrapper.find('[data-test="add-cost"]').exists()).toBe(false)
    await vi.waitFor(() => expect(logReads).toBe(2))
  })

  it('says when someone else added the cost meanwhile, and shows it', async () => {
    const [cof] = vehicle().records
    current = vehicle({ records: [{ ...cof!, canAddCost: true }] })
    let logReads = 0
    server.events.on('request:start', ({ request }) => {
      if (new URL(request.url).pathname === '/api/log-entries') logReads++
    })
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-cost"]', wrapper)
    await number(wrapper, 'record-amount-input', 70)
    current = vehicle({ records: [{ ...cof!, amount: 80, currency: 'NZD' }] })
    reply = () => problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    await click('[data-test="submit"]')
    await settle(1)

    expect(inBody('[data-test="form-error"]')?.textContent).toContain(
      'Someone else has added a cost',
    )
    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="record-amount"]').text()).toBe('Cost $80.00'),
    )
    await vi.waitFor(() => expect(logReads).toBe(2))
  })

  it('refuses a failed inspection in the future', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-record"]', wrapper)
    await select(wrapper, 'obligation', 'wof')
    await select(wrapper, 'result', 'failed')
    await type('failure-reason-input', 'Brakes')
    await date(wrapper, 'issued-on', '2999-12-10')
    await click('[data-test="submit"]')

    expect(feedback('issuedOn')).toContain('today or earlier')
    expect(sent).toEqual([])
  })

  it('adds a failed CoF with its reason, place and reading, and asks for no expiry date', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-record"]', wrapper)
    expect(inBody('[data-test="result"]')).toBeNull()
    await select(wrapper, 'obligation', 'cof')
    await select(wrapper, 'result', 'failed')
    expect(inBody('[data-test="expiry"]')).toBeNull()
    await date(wrapper, 'issued-on', '2026-12-10')
    await click('[data-test="submit"]')
    expect(sent).toEqual([])
    expect(feedback('failureReason')).toBe('Required.')

    await type('failure-reason-input', ' Worn tyres ')
    await type('place-name', 'VTNZ Albany')
    await type('place-address', '1 Main Road')
    await number(wrapper, 'paper-odometer', 409_500)
    await click('[data-test="submit"]')
    await settle(1)

    expect(sent[0]!.body).toMatchObject({
      obligationCode: 'cof',
      result: 'failed',
      expiryDate: null,
      failureReason: 'Worn tyres',
      placeName: 'VTNZ Albany',
      placeAddress: '1 Main Road',
      odometerKm: 409_500,
    })
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="record"]')).toHaveLength(3))
    const added = wrapper.findAll('[data-test="record"]')[0]!
    expect(added.find('[data-test="record-failed"]').text()).toBe('Failed')
    expect(added.find('[data-test="failure-reason"]').text()).toBe('Why it failed: Worn tyres')
    expect(added.find('[data-test="record-place"]').text()).toBe('VTNZ Albany, 1 Main Road')
    expect(added.text()).toContain('Odometer 409,500 km')
  })

  it('sends nothing of an inspection once the record is another kind', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-record"]', wrapper)
    await select(wrapper, 'obligation', 'wof')
    await select(wrapper, 'result', 'failed')
    await type('failure-reason-input', 'Brakes')
    await type('place-name', 'VTNZ')
    await select(wrapper, 'obligation', 'rego')
    expect(inBody('[data-test="result"]')).toBeNull()
    await date(wrapper, 'issued-on', '2026-12-10')
    await date(wrapper, 'expiry', '2027-12-10')
    await click('[data-test="submit"]')
    await settle(1)

    expect(sent[0]!.body).toMatchObject({
      obligationCode: 'rego',
      result: 'passed',
      expiryDate: '2027-12-10',
      failureReason: null,
      placeName: null,
    })
  })

  it('asks a RUC licence for its end reading instead of an expiry date', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-record"]', wrapper)
    await select(wrapper, 'obligation', 'ruc')
    expect(inBody('[data-test="expiry"]')).toBeNull()
    await date(wrapper, 'issued-on', '2026-12-10')
    await click('[data-test="submit"]')
    expect(sent).toEqual([])
    expect(feedback('endOdometerKm')).toBe('Required.')

    await number(wrapper, 'end-odometer', 420_000)
    await click('[data-test="submit"]')
    await settle(1)
    expect(sent[0]!.body).toMatchObject({
      obligationCode: 'ruc',
      expiryDate: null,
      endOdometerKm: 420_000,
    })
  })

  it('refuses an expiry date before the issue date before sending', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-record"]', wrapper)
    await select(wrapper, 'obligation', 'cof')
    await date(wrapper, 'issued-on', '2026-12-10')
    await date(wrapper, 'expiry', '2026-12-09')
    await click('[data-test="submit"]')

    expect(sent).toEqual([])
    expect(feedback('expiryDate')).toBe('The expiry date is on or after the issue date.')
  })

  it('adds a reading, which shows at the top and as the odometer', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-reading"]', wrapper)
    expect(inBody('[data-test="latest-reading"]')?.textContent).toContain('409,350 km')
    await number(wrapper, 'reading', 410_000)
    await click('[data-test="submit"]')
    await settle(1)

    expect(sent).toEqual([
      { method: 'POST', path: 'odometer-readings', body: { readingKm: 410_000 } },
    ])
    await vi.waitFor(() =>
      expect(wrapper.findAll('[data-test="reading"]')[0]!.text()).toContain('410,000 km'),
    )
    expect(wrapper.find('[data-test="odometer"]').text()).toBe('410,000 km')
  })

  it('refuses a reading lower than the latest, and shows the server refusing one too', async () => {
    const { wrapper } = await openAsOrgAdmin(`/vehicles/${vehicleId}`, detailLoaded)
    await click('[data-test="add-reading"]', wrapper)
    await number(wrapper, 'reading', 409_349)
    await click('[data-test="submit"]')
    expect(sent).toEqual([])
    expect(feedback('readingKm')).toBe('A reading cannot be lower than the latest one, 409,350 km.')

    // Another reading came in meanwhile: the API refuses this one on readingKm.
    reply = () =>
      fieldProblem('readingKm', 'A reading cannot be lower than the latest one, 409,500 km.')
    await number(wrapper, 'reading', 409_400)
    await click('[data-test="submit"]')
    await settle(1)
    await vi.waitFor(() =>
      expect(feedback('readingKm')).toBe(
        'A reading cannot be lower than the latest one, 409,500 km.',
      ),
    )
  })
})
