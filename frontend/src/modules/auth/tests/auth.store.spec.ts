import { delay, http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { createPinia, setActivePinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { mockDemoAccounts, mockDemoPassword, resetMockSession } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import {
  http as client,
  installAuth,
  refreshOnce,
  runningRefresh,
  uninstallAuth,
} from '@/shared/api/http'
import { today } from '@/shared/utils/dates'

// The same MSW handlers as mock mode.
const server = setupServer(...handlers)
const orgAdmin = mockDemoAccounts[0]!

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
// As main.ts builds it, with the persisted-state plugin, so a store that asked to be persisted would be.
function newPinia() {
  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)
  setActivePinia(pinia)
  const auth = useAuthStore()
  installAuth({
    accessToken: () => auth.accessToken,
    refresh: () => auth.refresh(),
    sessionEnded: auth.clear,
  })
  return auth
}

beforeEach(() => {
  resetMockSession()
  newPinia()
})
afterEach(() => {
  server.resetHandlers()
  server.events.removeAllListeners()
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

  it("takes today from the signed-in user's organisation, and from Auckland again once signed out", async () => {
    // 10:30 in the evening of the 14th in Sydney, half past midnight on the 15th in Auckland.
    const now = new Date('2026-12-14T11:30:00Z')
    server.use(
      http.get('/api/auth/me', () =>
        HttpResponse.json({
          ...orgAdmin,
          permissions: [],
          roles: [],
          timeZone: 'Australia/Sydney',
        }),
      ),
    )
    const auth = useAuthStore()
    expect(today(undefined, now)).toBe('2026-12-15')

    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    expect(today(undefined, now)).toBe('2026-12-14')

    auth.clear()
    expect(today(undefined, now)).toBe('2026-12-15')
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
    const auth = newPinia() // A reload: memory is gone, the cookie (mock session) is not.

    expect(await auth.restoreSession()).toBe(true)

    expect(auth.user?.email).toBe(orgAdmin.email)
  })

  it('a request made during the restore waits for its refresh instead of refreshing again', async () => {
    await useAuthStore().login({ email: orgAdmin.email, password: mockDemoPassword })
    const auth = newPinia()
    let refreshes = 0
    server.events.on('request:start', ({ request }) => {
      if (new URL(request.url).pathname === '/api/auth/refresh') refreshes++
    })

    const restore = auth.restoreSession()
    const me = await client.get('/api/auth/me')

    expect(me.status).toBe(200)
    expect(await restore).toBe(true)
    expect(refreshes).toBe(1)
  })

  it('without a session, restoring leaves the visitor signed out', async () => {
    const auth = useAuthStore()

    expect(await auth.restoreSession()).toBe(false)

    expect(auth.isSignedIn).toBe(false)
  })

  it('a sign-in waits for a slow session restore, so the restore cannot undo it', async () => {
    // The API is waking: the restore's refresh (no session yet) answers 401 after the sign-in has started.
    server.use(
      http.post('/api/auth/refresh', async () => {
        await delay(100)
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )
    const auth = useAuthStore()

    const restore = auth.restoreSession()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })

    expect(await restore).toBe(false)
    expect(auth.isSignedIn).toBe(true)
    expect(auth.user?.email).toBe(orgAdmin.email)
    expect(auth.accessToken).not.toBeNull()
  })

  it('a sign-in waits for a refused refresh already running, so it cannot clear the new session', async () => {
    const auth = useAuthStore()
    // A refresh for an old session is running (a 401 elsewhere) and will be refused.
    server.use(
      http.post('/api/auth/refresh', async () => {
        await delay(200)
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )
    const stale = refreshOnce(() => auth.refresh())

    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    await stale

    // Had the sign-in not waited, the refused refresh would have cleared the new session.
    expect(auth.isSignedIn).toBe(true)
    expect(auth.user?.email).toBe(orgAdmin.email)
  })

  it('a sign-in waits for a refresh a 401 started, and the session end it reports comes before the sign-in', async () => {
    const auth = useAuthStore()
    // An old request gets a 401; its refresh, through the interceptor, will be refused, and the interceptor
    // then reports the session as ended (sessionEnded clears the store, as in app/auth.ts).
    server.use(
      http.get('/api/old-page-data', () => HttpResponse.json({ status: 401 }, { status: 401 })),
      http.post('/api/auth/refresh', async () => {
        await delay(200)
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )
    const oldRequest = client.get('/api/old-page-data').catch(() => 'failed')
    await vi.waitFor(() => expect(runningRefresh()).not.toBeNull(), { interval: 5 })

    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })

    expect(await oldRequest).toBe('failed')
    expect(auth.isSignedIn).toBe(true)
    expect(auth.accessToken).toBe('mock-access-token:' + orgAdmin.email)
  })

  it('a sign-in waits for a successful refresh already running, so the old account token cannot replace the new one', async () => {
    const auth = useAuthStore()
    // A refresh for another account's session (the cookie's earlier sign-in) is running and will succeed.
    const oldAccountToken = 'mock-access-token:' + mockDemoAccounts[1]!.email
    server.use(
      http.post('/api/auth/refresh', async () => {
        await delay(200)
        return HttpResponse.json({
          accessToken: oldAccountToken,
          tokenType: 'Bearer',
          expiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
        })
      }),
    )
    const stale = refreshOnce(() => auth.refresh())

    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    await stale

    // Had the sign-in not waited, the old account's token would now sit next to the new user.
    expect(auth.accessToken).toBe('mock-access-token:' + orgAdmin.email)
    expect(auth.user?.email).toBe(orgAdmin.email)
  })

  it('reads the permissions again with a refresh, so the screens follow a changed role', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    const changed = { ...auth.user!, permissions: ['vehicle:read'] }
    server.use(http.get('/api/auth/me', () => HttpResponse.json(changed)))

    expect(await auth.refresh()).toBe(true)

    await vi.waitFor(() => expect(auth.hasPermission('todo:read')).toBe(false))
    expect(auth.hasPermission('vehicle:read')).toBe(true)
  })

  it('a user read again after signing out does not sign them back in', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    const user = auth.user!
    let answered = false
    server.use(
      http.get('/api/auth/me', async () => {
        await delay(50)
        answered = true
        return HttpResponse.json(user)
      }),
    )

    await auth.refresh()
    auth.clear()

    await vi.waitFor(() => expect(answered).toBe(true))
    await new Promise((resolve) => setTimeout(resolve, 50))
    expect(auth.isSignedIn).toBe(false)
  })

  it('a user read again before the password was changed does not bring the mark back', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    auth.passwordChangeRequired()
    const stale = { ...auth.user! }
    let answered = false
    server.use(
      http.get('/api/auth/me', async () => {
        await delay(50)
        answered = true
        return HttpResponse.json(stale)
      }),
    )

    await auth.refresh()
    auth.passwordChanged()

    await vi.waitFor(() => expect(answered).toBe(true))
    await new Promise((resolve) => setTimeout(resolve, 50))
    expect(auth.mustChangePassword).toBe(false)
  })

  it('a refused read of the user after a refresh ends, without refreshing for ever', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    let refreshes = 0
    server.events.on('request:start', ({ request }) => {
      if (new URL(request.url).pathname === '/api/auth/refresh') refreshes++
    })
    server.use(http.get('/api/auth/me', () => HttpResponse.json({ status: 401 }, { status: 401 })))

    expect(await refreshOnce(() => auth.refresh())).toBe(true)
    await new Promise((resolve) => setTimeout(resolve, 200))

    expect(refreshes).toBeLessThanOrEqual(2)
    expect(auth.isSignedIn).toBe(true)
  })

  it('stays signed out when the user cannot be loaded after sign-in', async () => {
    server.use(http.get('/api/auth/me', () => HttpResponse.json({ status: 500 }, { status: 500 })))
    const auth = useAuthStore()

    await expect(
      auth.login({ email: orgAdmin.email, password: mockDemoPassword }),
    ).rejects.toBeDefined()

    expect(auth.isSignedIn).toBe(false)
    expect(auth.accessToken).toBeNull()
  })

  it('signs out on the server and in memory', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })

    await auth.logout()

    expect(auth.isSignedIn).toBe(false)
    expect(auth.accessToken).toBeNull()
    expect(await auth.restoreSession()).toBe(false)
  })

  it.each([
    ['the server fails', () => HttpResponse.json({ status: 500 }, { status: 500 })],
    ['the network fails', () => HttpResponse.error()],
  ])(
    'keeps the session and throws when sign-out cannot reach the server (%s)',
    async (_, reply) => {
      const auth = useAuthStore()
      await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
      server.use(http.post('/api/auth/logout', reply))

      await expect(auth.logout()).rejects.toThrow()

      // The refresh token was not revoked, so the session is still there: say so rather than hide it.
      expect(auth.isSignedIn).toBe(true)
      server.resetHandlers()
      expect(await auth.restoreSession()).toBe(true)
    },
  )

  it('sign-out when the session has already ended (logout and refresh both 401): signed out', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    resetMockSession() // The server-side session is gone (revoked, expired).
    server.use(
      http.post('/api/auth/logout', () => HttpResponse.json({ status: 401 }, { status: 401 })),
    )

    await auth.logout()

    expect(auth.isSignedIn).toBe(false)
    expect(auth.accessToken).toBeNull()
  })

  it('a 401 on sign-out after a successful refresh is a failure: the session is kept', async () => {
    const auth = useAuthStore()
    await auth.login({ email: orgAdmin.email, password: mockDemoPassword })
    server.use(
      http.post('/api/auth/logout', () => HttpResponse.json({ status: 401 }, { status: 401 })),
    )

    await expect(auth.logout()).rejects.toThrow()

    // The refresh worked, so the cookie still signs this browser in: not signed out.
    expect(auth.isSignedIn).toBe(true)
  })

  it('a restore whose user cannot be loaded leaves no token behind', async () => {
    await useAuthStore().login({ email: orgAdmin.email, password: mockDemoPassword })
    const auth = newPinia()
    server.use(http.get('/api/auth/me', () => HttpResponse.json({ status: 500 }, { status: 500 })))

    await expect(auth.restoreSession()).rejects.toThrow()

    expect(auth.accessToken).toBeNull()
    expect(auth.isSignedIn).toBe(false)
  })
})
