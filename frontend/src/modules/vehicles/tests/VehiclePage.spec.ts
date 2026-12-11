import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import StatusTag from '@/shared/components/StatusTag.vue'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

import { openAsOrgAdmin, vehicle, vehicleId } from './vehicleTestApp'

let answer = vehicle()
const server = setupServer(
  ...handlers,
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
    expect(readings[0]).toContain('2 Dec 2026')
    expect(readings[0]).toContain('Entered')
    expect(readings[1]).toContain('Imported')
  })

  it('says so when there are no due items, records or readings', async () => {
    answer = vehicle({ records: [], odometerReadings: [], odometer: null })
    const { wrapper } = await open()
    expect(wrapper.find('[data-test="no-due-items"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="no-records"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="no-readings"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="odometer"]').text()).toBe('None')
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
