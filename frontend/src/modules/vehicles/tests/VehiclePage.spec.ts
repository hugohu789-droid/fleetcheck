import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import StatusTag from '@/shared/components/StatusTag.vue'
import { uninstallAuth } from '@/shared/api/http'
import { emptyLog } from '@/shared/testing/emptyLog'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

import type { Vehicle } from '../types'

import { openAsOrgAdmin, vehicle, vehicleId } from './vehicleTestApp'

let answer = vehicle()
const server = setupServer(
  emptyLog,
  ...handlers,
  http.get('/api/vehicles/:id/assignments', () => HttpResponse.json([])),
  http.get('/api/vehicles/:id', ({ params }) =>
    params.id === vehicleId
      ? HttpResponse.json(answer)
      : HttpResponse.json({ status: 404, title: 'Not Found' }, { status: 404 }),
  ),
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  answer = vehicle()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const loaded = '[data-test="vehicle-detail"], [data-test="empty-state"], [data-test="page-error"]'
const open = (id = vehicleId) => openAsOrgAdmin(`/vehicles/${id}`, loaded)

describe('vehicle page (specs/vehicles.md, Demo v1, part 1)', () => {
  it('shows the plate, make, model and year with the status tags, and the details', async () => {
    const { wrapper } = await open()
    expect(wrapper.find('[data-test="page-title"]').text()).toBe('KFT101')
    expect(wrapper.text()).toContain('Isuzu FVR 900 (2019)')
    expect(
      wrapper.findAll('[data-test="vehicle-tags"] [data-test="status-tag"]').map((t) => t.text()),
    ).toEqual(['In service', 'Unknown'])
    expect(wrapper.find('[data-test="vin"]').text()).toBe('JALFVR34L7000001')
    expect(wrapper.find('[data-test="odometer"]').text()).toBe('409,350 km')
    const details = wrapper.find('[data-test="vehicle-detail"]').text()
    for (const text of ['Commercial', 'Diesel', '15,000 kg', '14 Mar 2019'])
      expect(details).toContain(text)
  })

  it('shows the records in the order the API gives, newest first, with expiry or end reading', async () => {
    const { wrapper } = await open()
    const records = wrapper.findAll('[data-test="record"]').map((r) => r.text())
    expect(records).toHaveLength(2)
    expect(records[0]).toContain('CoF')
    expect(records[0]).toContain('COF-20431')
    expect(records[0]).toContain('2 Jun 2026')
    expect(records[0]).toContain('2 Dec 2026')
    expect(records[0]).toContain('Brake adjusters replaced')
    expect(records[1]).toContain('RUC')
    expect(records[1]).toContain('412,000 km')
  })

  it('shows the readings newest first, at the time in New Zealand', async () => {
    const { wrapper } = await open()
    const readings = wrapper.findAll('[data-test="reading"]').map((r) => r.text())
    // 22:30 UTC on 1 December is 11:30 am on 2 December in Auckland (NZDT, UTC+13).
    expect(readings[0]).toContain('409,350 km')
    expect(readings[0]).toContain('2 Dec 2026, 11:30:09 am')
    expect(readings[0]).toContain('Entered')
    expect(readings[1]).toContain('Imported')
  })

  it('names who added each record and reading, and the system for the rest', async () => {
    const { wrapper } = await openAsOrgAdmin(
      `/vehicles/${vehicleId}`,
      '[data-test="vehicle-detail"]',
    )
    expect(wrapper.findAll('[data-test="added-by"]').map((e) => e.text())).toEqual([
      'Added by Oscar User, 2 Jun 2026, 2:15:30 pm',
      'Added by System, 1 Mar 2026, 2:00:00 pm',
      'Added by Olivia Admin, 2 Dec 2026, 11:30:09 am',
      'Added by System, 1 Nov 2026, 2:00:00 pm',
    ])
  })

  it('says so when there are no due items, records or readings', async () => {
    answer = vehicle({ records: [], odometerReadings: [], odometer: null })
    const { wrapper } = await open()
    expect(wrapper.find('[data-test="no-due-items"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="no-records"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="no-readings"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="odometer"]').text()).toBe('None')
  })

  it('shows each due item with its own limit, status, reason and source (specs/compliance-engine.md, Demo v1)', async () => {
    const rule = (code: string, sourceUrl: string) => ({
      code,
      version: 1,
      sourceUrl,
      sourceCheckedOn: '2026-12-12',
    })
    answer = vehicle({
      dueItems: [
        {
          id: '01937000-0000-7000-8000-0000000000d1',
          obligationCode: 'cof',
          obligationName: 'Certificate of Fitness',
          status: 'overdue',
          dueDate: '2026-12-02',
          dueOdometerKm: null,
          reason: 'CoF expires on 2 December 2026 (CoF record COF-20431, issued 2 June 2026).',
          missingFact: null,
          rule: rule(
            'nz.cof',
            'https://www.nzta.govt.nz/vehicles/warrants-and-certificates/certificate-of-fitness',
          ),
        },
        {
          id: '01937000-0000-7000-8000-0000000000d2',
          obligationCode: 'ruc',
          obligationName: 'Road user charges',
          status: 'due_soon',
          dueDate: null,
          dueOdometerKm: 412000,
          reason:
            'RUC licence ends at 412,000 km (RUC record RUC-88120, issued 1 September 2026); latest reading 411,350 km.',
          missingFact: null,
          rule: rule('nz.ruc', 'https://www.nzta.govt.nz/vehicles/road-user-charges/about-ruc'),
        },
        {
          id: '01937000-0000-7000-8000-0000000000d3',
          obligationCode: 'rego',
          obligationName: 'Registration',
          status: 'missing_data',
          dueDate: null,
          dueOdometerKm: null,
          reason: 'No Registration record: enter the registration expiry date.',
          missingFact: 'registration expiry date',
          rule: rule(
            'nz.rego',
            'https://www.nzta.govt.nz/vehicles/licensing-rego/getting-your-vehicle-licence-rego',
          ),
        },
      ],
    })
    const { wrapper } = await open()
    const items = wrapper.findAll('[data-test="due-item"]')
    expect(items).toHaveLength(3)

    // A date limit, a distance limit, and none while data is missing: never one mixed with another.
    expect(items[0]!.text()).toContain('Certificate of Fitness')
    expect(items[0]!.text()).toContain('Overdue')
    expect(items[0]!.text()).toContain('2 Dec 2026')
    expect(items[1]!.text()).toContain('Due soon')
    expect(items[1]!.text()).toContain('412,000 km')
    expect(items[2]!.text()).toContain('Missing data')
    expect(items[2]!.text()).toContain('enter the registration expiry date')

    const source = items[0]!.find('[data-test="due-source"]')
    expect(source.attributes('href')).toBe(
      'https://www.nzta.govt.nz/vehicles/warrants-and-certificates/certificate-of-fitness',
    )
    expect(source.attributes('rel')).toBe('noopener noreferrer')
    expect(source.text()).toBe('Source, checked 12 Dec 2026')
  })

  describe('what a due item says about distance and the next step', () => {
    const due = (overrides: Partial<Vehicle['dueItems'][number]>): Vehicle['dueItems'][number] => ({
      id: '01937000-0000-7000-8000-0000000000d2',
      obligationCode: 'ruc',
      obligationName: 'Road user charges',
      status: 'due_soon',
      dueDate: null,
      dueOdometerKm: 412000,
      reason: 'RUC licence ends at 412,000 km.',
      missingFact: null,
      rule: {
        code: 'nz.ruc',
        version: 1,
        sourceUrl: 'https://x.test',
        sourceCheckedOn: '2026-12-12',
      },
      ...overrides,
    })
    const reading = (readingKm: number, daysAgo: number) => ({
      ...vehicle().odometer!,
      readingKm,
      recordedAt: new Date(Date.now() - daysAgo * 86_400_000).toISOString(),
    })
    const item = async () => (await open()).wrapper.find('[data-test="due-item"]')
    const has = (found: Awaited<ReturnType<typeof item>>, test: string) =>
      found.find(`[data-test="${test}"]`).exists()

    it.each([
      [411_350, '650 km left, counted from the reading of '],
      [412_000, '0 km past the end, by the reading of '],
      [412_120, '120 km past the end, by the reading of '],
    ])('counts from the latest reading, %i km, and names its date', async (km, text) => {
      answer = vehicle({ dueItems: [due({})], odometer: reading(km, 2) })
      const found = await item()
      expect(found.find('[data-test="due-distance"]').text()).toContain(text)
      expect(found.find('[data-test="due-distance"]').text()).toMatch(/\d{4}\.$/)
      expect(has(found, 'due-old-reading')).toBe(false)
    })

    it.each([
      [30, false],
      [31, true],
    ])('a reading %i days old is called old: %s', async (days, old) => {
      answer = vehicle({ dueItems: [due({ status: 'ok' })], odometer: reading(400_000, days) })
      const found = await item()
      expect(has(found, 'due-old-reading')).toBe(old)
      expect(has(found, 'due-add-reading')).toBe(old)
    })

    it('asks for a reading when there is none, not for another licence', async () => {
      answer = vehicle({ dueItems: [due({ status: 'missing_data' })], odometer: null })
      const found = await item()
      expect(has(found, 'due-distance')).toBe(false)
      expect(has(found, 'due-add-reading')).toBe(true)
      expect(has(found, 'due-add-record')).toBe(false)
    })

    it('opens the record form with the record the item asks for', async () => {
      answer = vehicle({
        dueItems: [due({ obligationCode: 'wof', status: 'overdue', dueOdometerKm: null })],
      })
      const { wrapper } = await open()
      const button = wrapper.find('[data-test="due-add-record"]')
      expect(button.text()).toBe('Add WoF record')
      await button.trigger('click')
      await vi.waitFor(() =>
        expect(document.querySelector('.n-drawer .n-base-selection')?.textContent).toContain('WoF'),
      )
    })

    it('says that reminders do not confirm a vehicle may be driven', async () => {
      const { wrapper } = await open()
      expect(wrapper.find('[data-test="due-basis"]').text()).toContain(
        'do not confirm that a vehicle may be driven',
      )
    })
  })

  it('shows a not-road-legal vehicle in red', async () => {
    answer = vehicle({ complianceStatus: 'overdue', notRoadLegal: true })
    const { wrapper } = await open()
    // Found from the root, which types the props; kept to the tags inside the part under test.
    const within = wrapper.find('[data-test="vehicle-tags"]').element
    const tags = wrapper.findAllComponents(StatusTag).filter((tag) => within.contains(tag.element))
    expect(tags.map((tag) => [tag.props('label'), tag.props('type')])).toEqual([
      ['In service', 'info'],
      ['Overdue', 'error'],
      ['Not road legal', 'error'],
    ])
  })

  it('says the vehicle was not found, for an unknown or another organisation’s ID, without a retry', async () => {
    const { wrapper } = await open('01937000-0000-7000-8000-00000000dead')
    expect(wrapper.find('[data-test="empty-title"]').text()).toBe('Vehicle not found')
    expect(wrapper.find('[data-test="page-retry"]').exists()).toBe(false)
  })

  it('shows an error with a retry that loads the vehicle', async () => {
    server.use(
      http.get('/api/vehicles/:id', () => HttpResponse.json({}, { status: 500 }), { once: true }),
    )
    const { wrapper } = await open()
    await wrapper.find('[data-test="page-retry"]').trigger('click')
    await vi.waitFor(() => expect(wrapper.find('[data-test="vehicle-detail"]').exists()).toBe(true))
  })

  it('links back to the list and marks Vehicles in the menu', async () => {
    const { wrapper } = await open()
    expect(wrapper.find('[data-test="back-to-list"]').attributes('href')).toBe('/vehicles')
    expect(wrapper.find('[data-test="sidebar"] a[href="/vehicles"]').exists()).toBe(true)
  })

  it('fits a 360 px phone', async () => {
    setViewport(360)
    const { wrapper } = await open()
    expect(wrapper.find('[data-test="vehicle-detail"]').exists()).toBe(true)
  })
})
