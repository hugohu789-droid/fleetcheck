import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it } from 'vitest'

import type { OrganisationList } from '@/modules/organisations/types'
import { http } from '@/shared/api/http'

import { organisationHandlers, resetMockOrganisations } from '../organisations'

const server = setupServer(...organisationHandlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => resetMockOrganisations())
afterAll(() => server.close())

async function list(query = '') {
  const response = await http.get<OrganisationList & { errors?: object }>(
    `/api/platform/organisations${query}`,
    { validateStatus: () => true },
  )
  return { status: response.status, body: response.data }
}

describe('organisations mock (SPEC 7.2)', () => {
  it('pages by code by default', async () => {
    const { body } = await list('?page=2&pageSize=5')
    expect(body.total).toBe(23)
    expect(body.page).toBe(2)
    expect(body.items.map((o) => o.code)).toEqual([
      'FC-0006',
      'FC-0007',
      'FC-0008',
      'FC-0009',
      'FC-0010',
    ])
  })

  it('never has more active users than the limit', async () => {
    const { body } = await list('?pageSize=100')
    expect(body.items.every((o) => o.activeUserCount <= o.userLimit)).toBe(true)
  })

  it('searches code and trading name, ignoring case', async () => {
    expect((await list('?search=KAURI')).body.items.map((o) => o.code)).toEqual(['FC-0001'])
    expect((await list('?search=fc-0023')).body.items.map((o) => o.tradingName)).toEqual([
      'Wellington Electrical',
    ])
  })

  it('filters by status', async () => {
    const { body } = await list('?status=suspended')
    expect(body.items.map((o) => o.tradingName)).toEqual([
      'Blue Mountains Coaches',
      'Canterbury Cranes',
    ])
  })

  it('sorts descending with -, and puts a subscription that does not end after every date', async () => {
    const byName = (await list('?sort=-tradingName&pageSize=100')).body.items.map(
      (o) => o.tradingName,
    )
    expect(byName).toEqual([...byName].sort().reverse())

    const ends = (await list('?sort=subscriptionEndDate&pageSize=100')).body.items.map(
      (o) => o.subscriptionEndDate,
    )
    const firstNull = ends.indexOf(null)
    expect(firstNull).toBeGreaterThan(0)
    expect(ends.slice(firstNull).every((d) => d === null)).toBe(true)
    expect(ends.slice(0, firstNull)).toEqual([...ends.slice(0, firstNull)].sort())
  })

  it('refuses a bad page, page size, sort or status with the fields named', async () => {
    const { status, body } = await list('?page=0&pageSize=101&sort=userLimit&status=gone')
    expect(status).toBe(400)
    expect(Object.keys(body.errors ?? {}).sort()).toEqual(['page', 'pageSize', 'sort', 'status'])
  })
})
