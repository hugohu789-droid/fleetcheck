import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'
import { resetMedia } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'

import { api, assignment, driverHandlers, id, resetApi } from './driverTestApi'

// A vehicle's drivers on the vehicle page (specs/vehicles.md, "Drivers and assignments", criteria 1 and 6).
vi.setConfig({ testTimeout: 20_000 })

const mia = { id: id(1), name: 'Mia Tane' }
const jack = { id: id(2), name: 'Jack Wilson' }
let vehicle: ApiSchema<'VehicleResponse'>
function resetVehicle() {
  vehicle = {
    id: id(503),
    plate: 'KFT303',
    make: 'Isuzu',
    model: 'FVR',
    year: 2019,
    jurisdictionCode: 'NZ',
    operationalStatus: 'in_service',
    complianceStatus: 'ok',
    reviewStatus: 'none',
    notRoadLegal: false,
    nextDue: null,
    assignedDrivers: [mia],
    assignedToMe: false,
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
    rowVersion: 7,
  } as ApiSchema<'VehicleResponse'>
  api.vehicleAssignments = [
    assignment(301, mia, 'KFT303', '2026-11-03'),
    assignment(302, jack, 'KFT303', '2026-08-01', '2026-10-31'),
  ]
}

const server = setupServer(
  ...driverHandlers,
  http.get('/api/vehicles/:id', () => HttpResponse.json(vehicle)),
  ...handlers,
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  resetApi()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const open = (permissions?: string[]) => {
  resetVehicle()
  return openAppAs(
    'Organisation Admin',
    `/vehicles/${id(503)}`,
    '[data-test="vehicle-drivers"]',
    permissions,
  )
}
const find = (name: string) => document.body.querySelector<HTMLElement>(`[data-test="${name}"]`)
async function click(name: string) {
  const element = find(name)
  if (!element) throw new Error(`no ${name}`)
  element.click()
  await flushPromises()
}

describe("a vehicle's drivers", () => {
  it('shows the current and past drivers, each a link', async () => {
    const { wrapper } = await open()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="assignment"]')).toHaveLength(2))
    expect(wrapper.findAll('[data-test="assignment"] a').map((a) => a.attributes('href'))).toEqual([
      `/drivers/${mia.id}`,
      `/drivers/${jack.id}`,
    ])
  })

  it('shows only the current names without driver:read, and never asks for the history', async () => {
    await open(['vehicle:read', 'vehicle:assign'])
    expect(find('current-drivers')?.textContent?.trim()).toBe('Mia Tane')
    expect(find('assign-driver')).toBeNull()
    expect(api.historyReads).toBe(0)
  })

  it('assigns a driver and reads the vehicle again', async () => {
    const { wrapper } = await open()
    await click('assign-driver')
    const select = () =>
      wrapper.findAllComponents(NSelect).find((s) => s.attributes('data-test') === 'choice')!
    await vi.waitFor(() =>
      expect(select().props('options')).toContainEqual({ value: jack.id, label: 'Jack Wilson' }),
    )
    select().vm.$emit('update:value', jack.id)
    vehicle = { ...vehicle, assignedDrivers: [jack, mia], plate: 'KFT303X' }
    await click('submit')

    await vi.waitFor(() =>
      expect(api.sent[0]?.body).toMatchObject({ vehicleId: id(503), driverId: jack.id }),
    )
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="assignment"]')).toHaveLength(3))
    await vi.waitFor(() => expect(wrapper.text()).toContain('KFT303X'))
  })

  it('offers no assigning on an archived vehicle', async () => {
    const opened = open()
    vehicle = { ...vehicle, operationalStatus: 'archived', assignedDrivers: [] }
    await opened
    expect(find('assign-driver')).toBeNull()
  })
})
