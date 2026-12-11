import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it } from 'vitest'
import { effectScope, ref } from 'vue'

import { useVehicle } from '../composables/useVehicle'
import { vehicle } from './vehicleTestApp'

const server = setupServer()
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => server.resetHandlers())
afterAll(() => server.close())

function run(id: string) {
  const scope = effectScope()
  const state = scope.run(() => useVehicle(ref(id)))!
  return { state, stop: () => scope.stop() }
}

describe('useVehicle', () => {
  it('loads the vehicle', async () => {
    server.use(http.get('/api/vehicles/:id', () => HttpResponse.json(vehicle())))
    const { state, stop } = run('a')
    await flushPromises()
    expect([state.vehicle.value?.plate, state.loading.value, state.failed.value]).toEqual([
      'KFT101',
      false,
      false,
    ])
    stop()
  })

  it('tells a missing vehicle (404) from a failure', async () => {
    server.use(http.get('/api/vehicles/:id', () => HttpResponse.json({}, { status: 404 })))
    const missing = run('a')
    await flushPromises()
    expect([missing.state.notFound.value, missing.state.failed.value]).toEqual([true, false])
    missing.stop()

    server.use(http.get('/api/vehicles/:id', () => HttpResponse.json({}, { status: 500 })))
    const broken = run('b')
    await flushPromises()
    expect([
      broken.state.notFound.value,
      broken.state.failed.value,
      broken.state.vehicle.value,
    ]).toEqual([false, true, null])
    broken.stop()
  })
})
