import { setupServer } from 'msw/node'
import { afterAll, beforeAll, describe, expect, it } from 'vitest'

import { http } from '@/shared/api/http'

import { authHandlers, mockDemoAccounts } from '../auth'

const server = setupServer(...authHandlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterAll(() => server.close())

const signedIn = `Bearer mock-access-token:${mockDemoAccounts[0]?.email}`

// Every status is returned, not thrown, so each test reads it.
function change(body: object, authorization: string | null = signedIn) {
  return http.post('/api/auth/change-password', body, {
    headers: authorization ? { Authorization: authorization } : {},
    validateStatus: () => true,
  })
}

describe('mock POST /api/auth/change-password (FR-A3)', () => {
  it('refuses a valid request with 403, since every mock account is a demo account', async () => {
    const response = await change({ currentPassword: 'anything', newPassword: 'New-password-1' })
    expect(response.status).toBe(403)
  })

  it('answers the request checks first, with 400 naming the field', async () => {
    const response = await change({ currentPassword: 'anything', newPassword: 'short' })
    expect(response.status).toBe(400)
    expect(Object.keys(response.data.errors)).toEqual(['NewPassword'])
  })

  it('refuses a new password of only white space with 400, as the API does', async () => {
    const response = await change({ currentPassword: 'anything', newPassword: ' '.repeat(8) })
    expect(response.status).toBe(400)
    expect(Object.keys(response.data.errors)).toEqual(['NewPassword'])
  })

  it('refuses a caller with no access token with 401', async () => {
    const response = await change(
      { currentPassword: 'anything', newPassword: 'New-password-1' },
      null,
    )
    expect(response.status).toBe(401)
  })
})
