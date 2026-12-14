import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { vi } from 'vitest'

import App from '@/App.vue'
import { appDirectives } from '@/app/directives'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { installAuth } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'
import { pageLoad } from '@/shared/testing/openApp'

/** The app at `path`, signed in as the shared Org Admin of Kauri Freight, once the page has loaded. */
export function openAsOrgAdmin(path: string, loaded: string) {
  return openAs('Organisation Admin', path, loaded)
}

/** The app at `path`, signed in as Kauri Freight's shared account with `role`, once the page has loaded. */
export async function openAs(role: string, path: string, loaded: string) {
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  const account = mockDemoAccounts.find(
    (a) => a.role === role && a.organisation === 'Kauri Freight',
  )!
  auth.user = mockUser(account)
  auth.accessToken = 'test-access-token'
  installAuth({
    accessToken: () => auth.accessToken,
    refresh: () => auth.refresh(),
    sessionEnded: () => auth.clear(),
  })
  const router = createAppRouter()
  await router.push(path)
  await router.isReady()
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, createAppI18n(), appDirectives(pinia)] },
    attachTo: document.body,
  })
  await vi.waitFor(() => {
    if (!wrapper.find(loaded).exists()) throw new Error('not loaded')
  }, pageLoad)
  await flushPromises()
  return { wrapper, router }
}

export const vehicleId = '01937000-0000-7000-8000-000000000001'

export function summary(
  overrides: Partial<ApiSchema<'VehicleSummaryResponse'>> = {},
): ApiSchema<'VehicleSummaryResponse'> {
  return {
    id: vehicleId,
    plate: 'KFT101',
    make: 'Isuzu',
    model: 'FVR 900',
    year: 2019,
    jurisdictionCode: 'NZ',
    operationalStatus: 'in_service',
    complianceStatus: 'unknown',
    notRoadLegal: false,
    nextDue: null,
    nextDueDistance: null,
    assignedDrivers: [],
    assignedToMe: false,
    mainPhotoId: null,
    ...overrides,
  }
}

const latest = {
  id: 'r2',
  readingKm: 409350,
  source: 'manual',
  recordedAt: '2026-12-01T22:30:09Z',
  addedBy: { id: 'u2', displayName: 'Olivia Admin' },
}

export function vehicle(
  overrides: Partial<ApiSchema<'VehicleResponse'>> = {},
): ApiSchema<'VehicleResponse'> {
  return {
    ...summary(),
    vin: 'JALFVR34L7000001',
    use: 'commercial',
    gvmKg: 15000,
    fuelType: 'diesel',
    firstRegisteredNz: '2019-03-14',
    firstRegisteredAnywhere: null,
    odometer: latest,
    dueItems: [],
    records: [
      {
        id: 'c1',
        obligationCode: 'cof',
        issuedOn: '2026-06-02',
        expiryDate: '2026-12-02',
        endOdometerKm: null,
        certificateNumber: 'COF-20431',
        notes: 'Brake adjusters replaced',
        result: 'passed',
        failureReason: null,
        placeName: null,
        placeAddress: null,
        odometerKm: null,
        addedBy: { id: 'u1', displayName: 'Oscar User' },
        addedAt: '2026-06-02T02:15:30Z',
        amount: null,
        currency: null,
        canAddCost: false,
        files: [],
      },
      {
        id: 'c2',
        obligationCode: 'ruc',
        issuedOn: '2026-03-01',
        expiryDate: null,
        endOdometerKm: 412000,
        certificateNumber: null,
        notes: null,
        result: 'passed',
        failureReason: null,
        placeName: null,
        placeAddress: null,
        odometerKm: null,
        addedBy: null,
        addedAt: '2026-03-01T01:00:00Z',
        amount: null,
        currency: null,
        canAddCost: false,
        files: [],
      },
    ],
    odometerReadings: [
      latest,
      {
        id: 'r1',
        readingKm: 405900,
        source: 'import',
        recordedAt: '2026-11-01T01:00:00Z',
        addedBy: null,
      },
    ],
    myAssignmentId: null,
    nextServiceDate: null,
    nextServiceKm: null,
    photos: [],
    rowVersion: 7,
    ...overrides,
  }
}
