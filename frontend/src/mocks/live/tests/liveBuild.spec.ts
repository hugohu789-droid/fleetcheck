// @vitest-environment node
import type { Plugin, UserConfig } from 'vite'
import { afterEach, describe, expect, it, vi } from 'vitest'

import { removeMockWorker } from '@/mocks/live/worker'

// vite.config.ts reads the live mock list to decide whether a live build includes MSW (SPEC 6.3).
async function liveBuildConfig(endpoints: string[]) {
  vi.resetModules()
  vi.doMock('@/mocks/live/list', async (original) => {
    const actual = await original<typeof import('@/mocks/live/list')>()
    const list = { endpoints, wholeResources: [] }
    return { ...actual, liveMockList: list, listedEndpoints: () => actual.listedEndpoints(list) }
  })
  const { default: viteConfig } = await import('../../../../vite.config')
  const config = (viteConfig as (env: object) => UserConfig)({
    mode: 'production',
    command: 'build',
  })
  const names = (config.plugins as Plugin[]).flat().map((p) => p.name)
  return { define: config.define, msw: names.some((n) => n.includes('msw')) }
}

afterEach(() => {
  vi.doUnmock('@/mocks/live/list')
})

describe('the live build (SPEC 6.3)', () => {
  it('has no MSW and no worker when nothing is listed', async () => {
    const config = await liveBuildConfig([])
    expect(config.define).toMatchObject({
      'import.meta.env.VITE_USE_MOCK': '"false"',
      'import.meta.env.VITE_LIVE_MOCKS': '"false"',
    })
    expect(config.msw).toBe(false)
  })

  it('starts MSW for the list, and emits the worker, while something is listed', async () => {
    const config = await liveBuildConfig(['GET /api/platform/organisations'])
    expect(config.define).toMatchObject({ 'import.meta.env.VITE_LIVE_MOCKS': '"true"' })
    expect(config.msw).toBe(true)
  })
})

describe('removeMockWorker', () => {
  function registration(scriptURL: string | undefined) {
    return {
      active: scriptURL === undefined ? null : { scriptURL },
      waiting: null,
      installing: null,
      unregister: vi.fn(() => Promise.resolve(true)),
    }
  }

  it('unregisters the MSW worker an earlier build registered, and no other', async () => {
    const msw = registration('https://fleetcheck.example/mockServiceWorker.js')
    const other = registration('https://fleetcheck.example/sw.js')
    const container = {
      getRegistrations: () => Promise.resolve([msw, other]),
    } as unknown as ServiceWorkerContainer
    await removeMockWorker(container)
    expect(msw.unregister).toHaveBeenCalledOnce()
    expect(other.unregister).not.toHaveBeenCalled()
  })

  it('does nothing where the browser has no service workers', async () => {
    await expect(removeMockWorker(undefined)).resolves.toBeUndefined()
  })
})
