import { delay, http as mock, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { http, installAuth, refreshOnce, uninstallAuth } from '@/shared/api/http'

// SPEC 6.3: the token on every request; on a 401 one refresh, shared by every request waiting on it,
// then a retry; a refused refresh ends the session.
const server = setupServer()

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  uninstallAuth()
})
afterAll(() => server.close())

function setup(initialToken: string | null, refreshResult = true, refreshMs = 10) {
  let token = initialToken
  const handlers = {
    accessToken: () => token,
    refresh: vi.fn(async () => {
      await new Promise((resolve) => setTimeout(resolve, refreshMs))
      // As the store does: a refused refresh clears the token.
      token = refreshResult ? 'fresh' : null
      return refreshResult
    }),
    sessionEnded: vi.fn(),
  }
  installAuth(handlers)
  return handlers
}

// Answers 200 only with the fresh token, 401 otherwise.
function protectedEndpoint(path: string) {
  return mock.get(path, ({ request }) =>
    request.headers.get('Authorization') === 'Bearer fresh'
      ? HttpResponse.json({ ok: true })
      : HttpResponse.json({ status: 401 }, { status: 401 }),
  )
}

describe('http client auth', () => {
  it('sends the access token from memory', async () => {
    setup('fresh')
    server.use(protectedEndpoint('/api/thing'))

    const { data } = await http.get('/api/thing')

    expect(data).toEqual({ ok: true })
  })

  it('refreshes once for requests that fail together, then retries each', async () => {
    const handlers = setup('expired')
    server.use(
      protectedEndpoint('/api/a'),
      protectedEndpoint('/api/b'),
      protectedEndpoint('/api/c'),
    )

    const results = await Promise.all(['/api/a', '/api/b', '/api/c'].map((p) => http.get(p)))

    expect(results.map((r) => r.status)).toEqual([200, 200, 200])
    expect(handlers.refresh).toHaveBeenCalledOnce()
    expect(handlers.sessionEnded).not.toHaveBeenCalled()
  })

  it('holds a request started while a refresh runs, then sends it with the new token', async () => {
    // A refresh slow enough to be still running when the late request starts.
    const handlers = setup('expired', true, 300)
    const lateTokens: (string | null)[] = []
    server.use(
      protectedEndpoint('/api/a'),
      mock.get('/api/late', ({ request }) => {
        lateTokens.push(request.headers.get('Authorization'))
        return HttpResponse.json({ ok: true })
      }),
    )

    const first = http.get('/api/a')
    await vi.waitFor(() => expect(handlers.refresh).toHaveBeenCalledOnce(), { interval: 5 })
    await http.get('/api/late')

    // Sent once, already with the new token: not first with the old one and then retried.
    expect(lateTokens).toEqual(['Bearer fresh'])
    expect((await first).status).toBe(200)
    expect(handlers.refresh).toHaveBeenCalledOnce()
  })

  it('retries a 401 sent with a token that has since been replaced, without refreshing again', async () => {
    const handlers = setup('expired')
    // While this request is on its way with the expired token, another refresh finishes.
    let calls = 0
    server.use(
      mock.get('/api/slow', async ({ request }) => {
        calls += 1
        if (calls === 1) {
          await handlers.refresh()
          return HttpResponse.json({ status: 401 }, { status: 401 })
        }
        return request.headers.get('Authorization') === 'Bearer fresh'
          ? HttpResponse.json({ ok: true })
          : HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )

    const { status } = await http.get('/api/slow')

    expect(status).toBe(200)
    expect(handlers.refresh).toHaveBeenCalledOnce() // The one made while it was on its way, no other.
  })

  it('a refused refresh with requests waiting: one refresh, one session end, no second refresh', async () => {
    const handlers = setup('expired', false, 100)
    const sent: (string | null)[] = []
    server.use(
      mock.get('/api/:name', ({ request }) => {
        sent.push(request.headers.get('Authorization'))
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )

    const first = http.get('/api/a')
    await vi.waitFor(() => expect(handlers.refresh).toHaveBeenCalledOnce(), { interval: 5 })
    const waiting = [http.get('/api/b'), http.get('/api/c')]

    for (const result of await Promise.allSettled([first, ...waiting])) {
      expect(result.status).toBe('rejected')
    }
    expect(handlers.refresh).toHaveBeenCalledOnce()
    expect(handlers.sessionEnded).toHaveBeenCalledOnce()
    // The waiting two go out with no token (there is no session) and their 401s do not refresh again.
    expect(sent).toEqual(['Bearer expired', null, null])
  })

  it('a 401 that arrives while another refresh runs (the session restore) joins it', async () => {
    const handlers = setup('expired', true, 100)
    let sent = false
    server.use(
      mock.get('/api/a', async ({ request }) => {
        sent = true
        if (request.headers.get('Authorization') === 'Bearer fresh') {
          return HttpResponse.json({ ok: true })
        }
        await delay(50) // The 401 arrives after the restore's refresh has started.
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )

    const request = http.get('/api/a') // Sent with the expired token, before the restore starts.
    await vi.waitFor(() => expect(sent).toBe(true), { interval: 5 })
    const restore = refreshOnce(handlers.refresh)

    expect((await request).status).toBe(200)
    expect(await restore).toBe(true)
    expect(handlers.refresh).toHaveBeenCalledOnce()
  })

  it('a refresh that fails (network) leaves the requests held during it free to refresh again', async () => {
    let token: string | null = 'expired'
    const refresh = vi
      .fn<() => Promise<boolean>>()
      .mockImplementationOnce(async () => {
        await new Promise((resolve) => setTimeout(resolve, 100))
        throw new Error('Network Error')
      })
      .mockImplementation(async () => {
        token = 'fresh'
        return true
      })
    installAuth({ accessToken: () => token, refresh, sessionEnded: vi.fn() })
    server.use(protectedEndpoint('/api/:name'))

    const first = http.get('/api/a')
    await vi.waitFor(() => expect(refresh).toHaveBeenCalledOnce(), { interval: 5 })
    const held = http.get('/api/b')

    await expect(first).rejects.toThrow()
    // The failed refresh did not show the session had ended, so the held request's 401 refreshes again.
    expect((await held).status).toBe(200)
    expect(refresh).toHaveBeenCalledTimes(2)
  })

  it('ends the session when the refresh is refused, without retrying', async () => {
    const handlers = setup('expired', false)
    const calls = vi.fn()
    server.use(
      mock.get('/api/thing', () => {
        calls()
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )

    await expect(http.get('/api/thing')).rejects.toMatchObject({ response: { status: 401 } })

    expect(handlers.sessionEnded).toHaveBeenCalledOnce()
    expect(calls).toHaveBeenCalledOnce()
  })

  it('retries only once: a second 401 with a fresh token is returned as it is', async () => {
    const handlers = setup('expired')
    server.use(
      mock.get('/api/forbidden', () => HttpResponse.json({ status: 401 }, { status: 401 })),
    )

    await expect(http.get('/api/forbidden')).rejects.toMatchObject({ response: { status: 401 } })

    expect(handlers.refresh).toHaveBeenCalledOnce()
  })

  it('does not refresh after a 401 from sign-in or from the refresh itself', async () => {
    const handlers = setup(null)
    server.use(
      mock.post('/api/auth/login', () => HttpResponse.json({ status: 401 }, { status: 401 })),
      mock.post('/api/auth/refresh', () => HttpResponse.json({ status: 401 }, { status: 401 })),
    )

    await expect(http.post('/api/auth/login', {})).rejects.toMatchObject({
      response: { status: 401 },
    })
    await expect(http.post('/api/auth/refresh')).rejects.toMatchObject({
      response: { status: 401 },
    })

    expect(handlers.refresh).not.toHaveBeenCalled()
  })

  it('leaves other errors alone', async () => {
    const handlers = setup('fresh')
    server.use(mock.get('/api/broken', () => HttpResponse.json({ status: 500 }, { status: 500 })))

    await expect(http.get('/api/broken')).rejects.toMatchObject({ response: { status: 500 } })

    expect(handlers.refresh).not.toHaveBeenCalled()
  })
})
