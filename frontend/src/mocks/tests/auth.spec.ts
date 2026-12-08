import { setupServer } from 'msw/node'
import { afterAll, beforeAll, describe, expect, it } from 'vitest'

import { http } from '@/shared/api/http'

import { authHandlers, mockDemoAccounts, mockDemoPassword, mockUser } from '../auth'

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
