import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it } from 'vitest'

import { mockDemoAccounts } from '@/mocks/auth'
import { handlers } from '@/mocks/handlers'

import { useDemoAccounts } from '../composables/useDemoAccounts'

const server = setupServer(...handlers)

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => server.resetHandlers())
afterAll(() => server.close())

describe('useDemoAccounts', () => {
  it('loads the demo accounts in the order the API gives', async () => {
    const demo = useDemoAccounts()

    await demo.load()

    expect(demo.accounts.value.map((a) => a.email)).toEqual(mockDemoAccounts.map((a) => a.email))
    expect(demo.demoMode.value).toBe(true)
    expect(demo.loading.value).toBe(false)
  })

  it('turns demo mode off on a 404', async () => {
    server.use(
      http.get('/api/auth/demo-accounts', () =>
        HttpResponse.json({ status: 404 }, { status: 404 }),
      ),
    )
    const demo = useDemoAccounts()

    await demo.load()

    expect(demo.demoMode.value).toBe(false)
    expect(demo.failed.value).toBe(false)
  })

  it('marks any other failure for a retry, and a retry clears it', async () => {
    server.use(
      http.get('/api/auth/demo-accounts', () =>
        HttpResponse.json({ status: 500 }, { status: 500 }),
      ),
    )
    const demo = useDemoAccounts()
    await demo.load()
    expect(demo.failed.value).toBe(true)
    expect(demo.demoMode.value).toBe(true)

    server.resetHandlers()
    await demo.load()

    expect(demo.failed.value).toBe(false)
    expect(demo.accounts.value).toHaveLength(5)
  })
})
