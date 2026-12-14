import { afterEach, describe, expect, it, vi } from 'vitest'

import { startMocks } from '../start'

const started = vi.hoisted(() => ({ mock: vi.fn(), live: vi.fn(), remove: vi.fn() }))
vi.mock('../browser', () => ({ startMockWorker: started.mock }))
vi.mock('../live/start', () => ({ startLiveMocksOrContinue: started.live }))
vi.mock('../live/worker', () => ({ removeMockWorker: started.remove }))

describe('startMocks: what main.ts starts before the app (SPEC 6.3)', () => {
  afterEach(() => {
    vi.unstubAllEnvs()
    vi.clearAllMocks()
  })

  it.each([
    { mode: 'mock mode', mock: 'true', live: '', calls: [1, 0, 0] },
    { mode: 'live mocks, never stopping the app', mock: '', live: 'true', calls: [0, 1, 0] },
    { mode: 'no mocks: the old worker is removed', mock: '', live: '', calls: [0, 0, 1] },
  ])('$mode', async ({ mock, live, calls }) => {
    vi.stubEnv('VITE_USE_MOCK', mock)
    vi.stubEnv('VITE_LIVE_MOCKS', live)

    await startMocks()

    expect([started.mock, started.live, started.remove].map((f) => f.mock.calls.length)).toEqual(
      calls,
    )
  })
})
