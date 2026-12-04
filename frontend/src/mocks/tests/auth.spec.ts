import { describe, expect, it } from 'vitest'

import { mockDemoAccounts, mockUser } from '../auth'

describe('mockUser', () => {
  it('gives each demo account its organisation, null for the Super Admin, and marks it a demo account', () => {
    expect(
      mockDemoAccounts.map((a) => [a.email, mockUser(a).organisationName, mockUser(a).isDemo]),
    ).toEqual(mockDemoAccounts.map((a) => [a.email, a.organisation, true]))
    const superAdmin = mockDemoAccounts.find((a) => a.organisation === null)
    expect(superAdmin && mockUser(superAdmin).organisationName).toBeNull()
  })
})
