import { setupServer } from 'msw/node'
import { createPinia, setActivePinia } from 'pinia'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { mockDemoAccounts, mockDemoPassword, resetMockSession } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { installAuth, uninstallAuth } from '@/shared/api/http'

// The same MSW handlers as mock mode.
const server = setupServer(...handlers)
const orgAdmin = mockDemoAccounts[0]!

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => {
  setActivePinia(createPinia())
  resetMockSession()
  const auth = useAuthStore()
  installAuth({
    accessToken: () => auth.accessToken,
    refresh: () => auth.refresh(),
    sessionEnded: auth.clear,
  })
})
afterEach(() => {
  server.resetHandlers()
  uninstallAuth()
})
afterAll(() => server.close())

describe('auth store', () => {
  it('signs in: keeps the token in memory and loads the user with their permissions', async () => {
    const auth = useAuthStore()

    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })

    expect(auth.isSignedIn).toBe(true)
    expect(auth.user?.displayName).toBe(orgAdmin.displayName)
    expect(auth.accessToken).not.toBeNull()
    expect(auth.hasPermission('vehicle:write')).toBe(true)
    expect(auth.hasPermission('tenant:manage')).toBe(false)
  })

  it('never writes the token to web storage', async () => {
    const auth = useAuthStore()

    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })

    const stored = [localStorage, sessionStorage].flatMap((s) =>
      Object.keys(s).map((k) => s.getItem(k) ?? ''),
    )
    expect(stored.some((v) => v.includes(auth.accessToken!))).toBe(false)
  })

  it('throws on wrong credentials and stays signed out', async () => {
    const auth = useAuthStore()

    await expect(auth.login({ email: orgAdmin.email, password: 'wrong' })).rejects.toMatchObject({
      response: { status: 401 },
    })

    expect(auth.isSignedIn).toBe(false)
    expect(auth.accessToken).toBeNull()
  })

  it('restores a session from the refresh-token cookie after a reload', async () => {
    await useAuthStore().login({ email: orgAdmin.email, password: mockDemoPassword })
    setActivePinia(createPinia()) // A reload: memory is gone, the cookie (mock session) is not.
    const auth = useAuthStore()
    installAuth({
      accessToken: () => auth.accessToken,
      refresh: () => auth.refresh(),
      sessionEnded: auth.clear,
    })

    expect(await auth.restoreSession()).toBe(true)

    expect(auth.user?.email).toBe(orgAdmin.email)
  })

  it('without a session, restoring leaves the visitor signed out', async () => {
    const auth = useAuthStore()

    expect(await auth.restoreSession()).toBe(false)

    expect(auth.isSignedIn).toBe(false)
  })

  it('signs out on the server and in memory', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })

    await auth.logout()

    expect(auth.isSignedIn).toBe(false)
    expect(auth.accessToken).toBeNull()
    expect(await auth.restoreSession()).toBe(false)
  })
})
