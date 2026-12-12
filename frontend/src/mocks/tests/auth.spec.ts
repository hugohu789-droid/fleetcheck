import { setupServer } from 'msw/node'
import { afterAll, beforeAll, describe, expect, it } from 'vitest'

import { http } from '@/shared/api/http'

import {
  authHandlers,
  mockDemoAccounts,
  mockDemoPassword,
  mockSuperAdmin,
  mockUser,
  resetMockSession,
} from '../auth'

const server = setupServer(...authHandlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterAll(() => server.close())

describe('mockUser', () => {
  it('gives each demo account its organisation and marks it a demo account', () => {
    expect(
      mockDemoAccounts.map((a) => [
        a.email,
        mockUser(a).organisationName,
        mockUser(a).isDemo,
        mockUser(a).isPlatformUser,
      ]),
    ).toEqual(mockDemoAccounts.map((a) => [a.email, a.organisation, true, false]))
  })
})

describe('mock shared accounts (FR-A4)', () => {
  it('lists no Super Admin, and the mock sign-in accepts the old one no more', async () => {
    expect(mockDemoAccounts.map((a) => a.role)).not.toContain('Super Admin')

    const response = await http.post(
      '/api/auth/login',
      { email: 'superadmin@demo.fleetcheck.test', password: mockDemoPassword },
      { validateStatus: () => true },
    )

    expect(response.status).toBe(401)
  })
})

describe('the mock-only Super Admin (SPEC 6.3)', () => {
  const email = 'superadmin@mock.fleetcheck.test'

  it('signs in with the public mock password, and /me describes a platform user', async () => {
    resetMockSession()
    const login = await http.post('/api/auth/login', { email, password: mockDemoPassword })
    const me = await http.get('/api/auth/me', {
      headers: { Authorization: `Bearer ${login.data.accessToken}` },
    })

    expect(me.data).toMatchObject({
      email,
      isPlatformUser: true,
      roles: [{ code: 'super_admin', name: 'Super Admin' }],
      organisationName: null,
      isDemo: false,
    })
    expect(me.data).toEqual(mockSuperAdmin)
    expect(mockSuperAdmin.permissions).toContain('tenant:manage')
  })

  it('is refused with another password', async () => {
    const response = await http.post(
      '/api/auth/login',
      { email, password: 'not-the-mock-password' },
      { validateStatus: () => true },
    )
    expect(response.status).toBe(401)
  })

  it('is not listed on the sign-in page', async () => {
    const response = await http.get('/api/auth/demo-accounts')
    expect(response.data.map((a: { email: string }) => a.email)).not.toContain(email)
  })

  it('cannot change its fixed, public password', async () => {
    resetMockSession()
    const login = await http.post('/api/auth/login', { email, password: mockDemoPassword })
    const response = await http.post(
      '/api/auth/change-password',
      { currentPassword: mockDemoPassword, newPassword: 'another-password-2026' },
      {
        headers: { Authorization: `Bearer ${login.data.accessToken}` },
        validateStatus: () => true,
      },
    )
    expect(response.status).toBe(403)
  })
})
