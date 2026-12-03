import { describe, expect, it, vi } from 'vitest'

import { reportUnhandledApiRequest } from '@/mocks/unhandled'

function defaults() {
  return { warn: vi.fn(), error: vi.fn() }
}

describe('reportUnhandledApiRequest', () => {
  it('reports an /api request with no mock handler as an error', () => {
    const d = defaults()
    reportUnhandledApiRequest('http://localhost:5173/api/vehicles', d)
    expect(d.error).toHaveBeenCalledOnce()
  })

  it('lets other requests (Vite modules, assets) through silently', () => {
    const d = defaults()
    reportUnhandledApiRequest('http://localhost:5173/src/main.ts', d)
    expect(d.error).not.toHaveBeenCalled()
    expect(d.warn).not.toHaveBeenCalled()
  })
})
