import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'

import { mockDemoAccounts } from '@/mocks/auth'
import { errorStatus } from '@/shared/api/errors'

import { getDemoAccounts, login, refresh } from '../api/auth'

const server = setupServer()
let calls = 0

/** Answers with these statuses in turn, and then with the last one for good; 200 carries `body`. */
function answer(method: 'get' | 'post', path: string, statuses: number[], body: object) {
  server.use(
    http[method](path, () => {
      const status = statuses[Math.min(calls++, statuses.length - 1)]
      return HttpResponse.json(status === 200 ? body : { status }, { status })
    }),
  )
}

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => {
  calls = 0
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'], shouldAdvanceTime: true })
})
afterEach(() => {
  vi.useRealTimers()
  server.resetHandlers()
})
afterAll(() => server.close())

describe('while the demo wakes up (502 from Nginx)', () => {
  const token = { accessToken: 'token', expiresInSeconds: 900 }

  it.each([
    ['the demo accounts', 'get', '/api/auth/demo-accounts', mockDemoAccounts, getDemoAccounts],
    ['a refresh', 'post', '/api/auth/refresh', token, refresh],
    [
      'a sign-in',
      'post',
      '/api/auth/login',
      token,
      () => login({ email: 'a@example.com', password: 'x' }),
    ],
  ] as const)('repeats %s until the API answers', async (_, method, path, body, call) => {
    answer(method, path, [502, 502, 200], body)

    const result = call()
    await vi.advanceTimersByTimeAsync(5_000)

    expect(await result).toEqual(body)
    expect(calls).toBe(3)
  })

  it('gives up after the wake-up time', async () => {
    answer('get', '/api/auth/demo-accounts', [502], {})

    const result = getDemoAccounts().catch(errorStatus)
    await vi.advanceTimersByTimeAsync(60_000)

    expect(await result).toBe(502)
    expect(calls).toBeGreaterThan(10)
  })

  it.each([401, 404, 429, 500, 503])('does not repeat a %i, which is an answer', async (status) => {
    answer('post', '/api/auth/login', [status], {})

    const result = login({ email: 'a@example.com', password: 'x' }).catch(errorStatus)
    await vi.advanceTimersByTimeAsync(5_000)

    expect(await result).toBe(status)
    expect(calls).toBe(1)
  })
})
