import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NInputNumber, NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'
import { emptyLog } from '@/shared/testing/emptyLog'
import { resetMedia } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'

import { api, assignment, driverHandlers, id, problem, resetApi } from './driverTestApi'

// A vehicle's drivers on the vehicle page (specs/vehicles.md, "Drivers and assignments", criteria 1 and 6).

const mia = { id: id(1), name: 'Mia Tane', licenceExpired: false }
const jack = { id: id(2), name: 'Jack Wilson', licenceExpired: false }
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
    nextDueDistance: null,
    assignedDrivers: [mia],
    assignedToMe: false,
    mainPhotoId: null,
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
    nextServiceDate: null,
    nextServiceKm: null,
    photos: [],
    rowVersion: 7,
  } as ApiSchema<'VehicleResponse'>
  api.vehicleAssignments = [
    assignment(301, mia, 'KFT303', '2026-11-03'),
    assignment(302, jack, 'KFT303', '2026-08-01', '2026-10-31'),
  ]
}

const server = setupServer(
  emptyLog,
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
    const texts = wrapper.findAll('[data-test="assignment"]').map((a) => a.text())
    expect(texts[0]).toContain('Assigned by Olivia Admin, 3 Nov 2026, 9:05:07 am')
    expect(texts[0]).not.toContain('Ended by')
    expect(texts[1]).toContain('Ended by Oscar User, 30 Nov 2026, 4:30:45 pm')
  })

  it('names the system for an assignment nobody signed in made or ended', async () => {
    const opened = open()
    api.vehicleAssignments = [
      {
        ...assignment(303, jack, 'KFT303', '2026-08-01', '2026-10-31'),
        assignedBy: null,
        endedBy: null,
      },
    ]
    const { wrapper } = await opened
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="assignment"]')).toHaveLength(1))
    expect(wrapper.find('[data-test="assigned-by"]').text()).toBe(
      'Assigned by System, 3 Nov 2026, 9:05:07 am',
    )
    expect(wrapper.find('[data-test="ended-by"]').text()).toBe(
      'Ended by System, 30 Nov 2026, 4:30:45 pm',
    )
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
      expect(select().props('options')).toContainEqual(
        expect.objectContaining({ value: jack.id, label: 'Jack Wilson' }),
      ),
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

  it('says that a driver whose licence has expired must not drive, and keeps the vehicle theirs', async () => {
    const opened = open()
    vehicle = { ...vehicle, assignedDrivers: [{ ...mia, licenceExpired: true }, jack] }
    const { wrapper } = await opened
    expect(wrapper.findAll('[data-test="licence-expired"]').map((a) => a.text())).toEqual([
      'Mia Tane: Licence expired: must not drive.',
    ])
    expect(wrapper.findAll('[data-test="assignment"]')).toHaveLength(2)
  })

  it('offers no assigning on an archived vehicle', async () => {
    const opened = open()
    vehicle = { ...vehicle, operationalStatus: 'archived', assignedDrivers: [] }
    await opened
    expect(find('assign-driver')).toBeNull()
  })
})

describe('returning a vehicle', () => {
  // What the Driver role may do: no driver:read, so no history is read.
  const driverRole = ['vehicle:read', 'vehicle_record:write', 'vehicle:return']
  const openMine = (permissions = driverRole) => {
    const opened = open(permissions)
    vehicle = { ...vehicle, assignedToMe: true, myAssignmentId: id(301) }
    return opened
  }

  it('asks first, sends the last reading and goes back to the list', async () => {
    const { wrapper, router } = await openMine()
    await click('return-vehicle')
    expect(find('return-text')?.textContent).toContain('You cannot take it back yourself')
    expect(api.sent).toEqual([])

    wrapper
      .findAllComponents(NInputNumber)
      .find((i) => i.attributes('data-test') === 'return-reading')!
      .vm.$emit('update:value', 410_000)
    await click('return-confirm')

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('vehicles'))
    expect(api.sent).toEqual([
      {
        method: 'POST',
        path: `/vehicle-assignments/${id(301)}/return`,
        body: { readingKm: 410_000 },
      },
    ])
    expect(api.historyReads).toBe(0)
  })

  it('shows a reading the API refuses under its field, and stays', async () => {
    const { router } = await openMine()
    api.replies.set(
      `/vehicle-assignments/${id(301)}/return`,
      problem(400, { errors: { readingKm: ['A reading cannot be lower than the latest one.'] } }),
    )
    await click('return-vehicle')
    await click('return-confirm')

    await vi.waitFor(() =>
      expect(find('readingKm-item')?.textContent).toContain('cannot be lower than the latest one'),
    )
    expect(router.currentRoute.value.name).toBe('vehicle')
  })

  it('does not say so to someone who assigns vehicles', async () => {
    await openMine([...driverRole, 'vehicle:assign'])
    await click('return-vehicle')
    expect(find('return-text')?.textContent?.trim()).toBe('You return KFT303 today, at once.')
  })

  it('is offered only on a vehicle the user has, and with the permission', async () => {
    await open(driverRole)
    expect(find('return-vehicle')).toBeNull()
    document.body.innerHTML = ''
    uninstallAuth()

    await openMine(['vehicle:read'])
    expect(find('return-vehicle')).toBeNull()
  })
})
