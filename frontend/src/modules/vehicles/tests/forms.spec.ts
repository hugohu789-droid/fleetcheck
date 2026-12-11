import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, beforeAll, describe, expect, it } from 'vitest'

import { http as client } from '@/shared/api/http'

import { optional, writeErrorMessage } from '../forms'

// Real failed calls through the shared client, so the errors are shaped as the forms get them.
const server = setupServer(
  http.get('/api/test/:status', ({ params }) =>
    params.status === 'none'
      ? HttpResponse.error()
      : HttpResponse.json(
          params.status === 'changed'
            ? { status: 409, type: 'urn:fleetcheck:problem:row-changed', detail: 'anything' }
            : { status: Number(params.status) },
          { status: params.status === 'changed' ? 409 : Number(params.status) },
        ),
  ),
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterAll(() => server.close())

const t = (key: string) => key
async function failure(status: string): Promise<unknown> {
  try {
    await client.get(`/api/test/${status}`)
  } catch (error) {
    return error
  }
  throw new Error('the call did not fail')
}

describe('writeErrorMessage (docs/frontend.md, Forms)', () => {
  it('leaves a 400 to the inputs', async () => {
    expect(writeErrorMessage(await failure('400'), () => true, t)).toBeNull()
  })

  it('reads a changed record by its problem type, not its text', async () => {
    expect(writeErrorMessage(await failure('changed'), () => false, t)).toBe(
      'vehicles.write.rowChanged',
    )
  })

  it.each([
    ['403', 'vehicles.write.forbidden'],
    ['404', 'vehicles.write.notFound'],
    ['409', 'vehicles.write.failed'],
    ['500', 'vehicles.write.failed'],
    ['none', 'vehicles.write.unreachable'],
  ])('says what went wrong for status %s', async (status, key) => {
    expect(writeErrorMessage(await failure(status), () => false, t)).toBe(key)
  })
})

describe('optional', () => {
  it('trims, and sends blank as none', () => {
    expect(optional('  W-1 ')).toBe('W-1')
    expect(optional('   ')).toBeNull()
  })
})
