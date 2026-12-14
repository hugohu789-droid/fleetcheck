import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

import { http, HttpResponse } from 'msw'
import { afterEach, describe, expect, it, vi } from 'vitest'

import {
  isLiveMocked,
  listProblems,
  liveHandlerProblems,
  openApiEndpoints,
  openApiProblems,
  parseEndpoint,
  sameEndpoint,
} from '@/mocks/live/endpoints'
import { liveCandidateHandlers } from '@/mocks/live/handlers'
import type { LiveMockList } from '@/mocks/live/list'
import { listedEndpoints, liveMockList } from '@/mocks/live/list'
import {
  handlerEndpoint,
  liveHandlers,
  liveStartTimeoutMs,
  startLiveMocksOrContinue,
} from '@/mocks/live/start'

// The committed API description (Vitest runs from frontend/), kept current by the back end's OpenApiSnapshotTests (SPEC 6.3).
const openApi = JSON.parse(
  readFileSync(resolve(process.cwd(), '../backend/openapi.json'), 'utf8'),
) as { paths: Record<string, object> }
const built = openApiEndpoints(openApi)

const ok = () => HttpResponse.json({})

describe('endpoint matching (SPEC 6.3; #88 design round 2)', () => {
  const same = (a: string, b: string) => sameEndpoint(parseEndpoint(a), parseEndpoint(b))

  it('matches the method as well as the path', () => {
    expect(same('GET /api/users/{id}', 'GET /api/users/{id}')).toBe(true)
    expect(same('GET /api/users/{id}', 'PUT /api/users/{id}')).toBe(false)
  })

  it('matches a parameter of any name, written as SPEC or as MSW writes it', () => {
    expect(
      same(
        'GET /api/platform/organisations/{id}',
        'get /api/platform/organisations/{organisationId}',
      ),
    ).toBe(true)
    expect(same('GET /api/users/:id', 'GET /api/users/{id}')).toBe(true)
  })

  it('never matches a parameter with a fixed segment, or paths of other lengths', () => {
    expect(same('GET /api/users/{id}', 'GET /api/users/me')).toBe(false)
    expect(same('GET /api/users/{id}', 'GET /api/users')).toBe(false)
    expect(same('POST /api/users/{id}/disable', 'POST /api/users/{id}/enable')).toBe(false)
  })

  it('ignores a trailing slash', () => {
    expect(same('GET /api/users/', 'GET /api/users')).toBe(true)
  })

  it('refuses text that is not "METHOD /path"', () => {
    expect(() => parseEndpoint('/api/users')).toThrow()
    expect(() => parseEndpoint('GET api/users')).toThrow()
  })
})

describe('the live mock list (src/mocks/live/list.ts)', () => {
  it('is well formed: no auth endpoint, none twice, whole resources name what is still to build', () => {
    expect(listProblems(liveMockList)).toEqual([])
  })

  it('lists no built endpoint, except of a resource listed whole, and every built endpoint of one', () => {
    expect(openApiProblems(liveMockList, built)).toEqual([])
  })

  it('is what the live site starts: one handler per listed endpoint, none for another', () => {
    expect(liveHandlerProblems(liveMockList, liveHandlers().map(handlerEndpoint))).toEqual([])
  })

  it('reads the API description, which has the built endpoints', () => {
    expect(built.some((e) => sameEndpoint(e, parseEndpoint('PUT /api/users/{id}')))).toBe(true)
  })
})

// The checks above on lists that break each rule, so a passing run on the real list means something.
describe('the list checks', () => {
  const whole = (endpoints: string[], notFinished = ['a filter']): LiveMockList => ({
    endpoints: [],
    wholeResources: [{ path: '/api/users', notFinished, endpoints }],
  })

  it('refuses an auth endpoint, a duplicate, a bad entry and a whole resource with nothing left', () => {
    expect(listProblems({ endpoints: ['POST /api/auth/login'], wholeResources: [] })).toHaveLength(
      1,
    )
    expect(
      listProblems({ endpoints: ['GET /api/a/{x}', 'GET /api/a/{y}'], wholeResources: [] }),
    ).toHaveLength(1)
    expect(listProblems({ endpoints: ['/api/a'], wholeResources: [] })).toHaveLength(1)
    expect(listProblems(whole(['GET /api/users'], []))).toHaveLength(1)
    expect(listProblems(whole(['GET /api/vehicles']))).toHaveLength(1)
  })

  it('finds an endpoint still to build that its whole resource does not list', () => {
    expect(listProblems(whole(['GET /api/users'], ['POST /api/users', 'a filter']))).toEqual([
      'still to build under /api/users but not listed: POST /api/users',
    ])
    expect(listProblems(whole(['POST /api/users'], ['POST /api/users']))).toEqual([])
  })

  it('finds a built endpoint that a listed parameter would answer too', () => {
    const list: LiveMockList = { endpoints: ['GET /api/things/{id}'], wholeResources: [] }
    const things = ['GET /api/things/me', 'PUT /api/things/me', 'GET /api/things'].map(
      parseEndpoint,
    )
    expect(openApiProblems(list, things)).toEqual([
      'built, but a listed endpoint would answer it: GET /api/things/me',
    ])
  })

  it('finds a built endpoint left on the list', () => {
    expect(openApiProblems({ endpoints: ['GET /api/health'], wholeResources: [] }, built)).toEqual([
      'built, so no longer mocked: GET /api/health',
    ])
  })

  it('does not call an unbuilt endpoint stale because another method on its path is built', () => {
    expect(
      openApiProblems({ endpoints: ['DELETE /api/users/{id}'], wholeResources: [] }, built),
    ).toEqual([])
  })

  it('finds a built endpoint of a resource listed whole that is missing, by method', () => {
    const list = whole(['GET /api/users', 'GET /api/users/{id}', 'POST /api/users'])
    const unlisted = [
      'PUT /api/users/{id}',
      'POST /api/users/{id}/disable',
      'POST /api/users/{id}/enable',
      'POST /api/users/{id}/reset-password',
    ]
    expect(openApiProblems(list, built)).toEqual(
      unlisted.map((e) => `built under /api/users but not listed: ${e.replace('{id}', '{}')}`),
    )
    expect(
      openApiProblems(whole([...list.wholeResources[0]!.endpoints, ...unlisted]), built),
    ).toEqual([])
  })

  it('finds a listed endpoint without its one handler, and a handler for an unlisted endpoint', () => {
    const list: LiveMockList = { endpoints: ['GET /api/a', 'POST /api/a'], wholeResources: [] }
    const handlers = [http.get('/api/a', ok), http.get('/api/b', ok)].map(handlerEndpoint)
    expect(liveHandlerProblems(list, handlers)).toEqual([
      'POST /api/a has 0 live handlers, not 1',
      'live handler for an endpoint not on the list: GET /api/b',
    ])
  })

  it('starts only the candidate handlers whose endpoint is listed', () => {
    const list: LiveMockList = { endpoints: ['GET /api/a/{id}'], wholeResources: [] }
    const started = liveHandlers([http.get('/api/a/:id', ok), http.put('/api/a/:id', ok)], list)
    expect(started.map((h) => h.info.header)).toEqual(['GET /api/a/:id'])
  })
})

describe('live candidate handlers', () => {
  it('never include an auth endpoint, so its mocks are not in the live build', () => {
    expect(
      liveCandidateHandlers.map(handlerEndpoint).filter((e) => e.segments[1] === 'auth'),
    ).toEqual([])
  })

  // The candidates are the handlers of contracts not fully built (SPEC 7.2). One whose endpoint is not
  // listed means a contract endpoint was left off the list, and its call would reach the server while
  // the rest of its screen is mocked. When an API task builds an endpoint, its handler leaves the
  // candidates for src/mocks/handlers.ts (mock mode only).
  it('are all on the list, so no contract endpoint is left off it', () => {
    const listed = listedEndpoints(liveMockList).map(parseEndpoint)
    const unlisted = liveCandidateHandlers
      .map(handlerEndpoint)
      .filter((h) => !listed.some((l) => sameEndpoint(l, h)))
    expect(unlisted).toEqual([])
  })
})

describe('startLiveMocksOrContinue (#90 round 1)', () => {
  afterEach(() => {
    vi.useRealTimers()
    vi.restoreAllMocks()
  })

  it('resolves when the worker cannot start, so the app still mounts', async () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => {})
    await expect(
      startLiveMocksOrContinue(() => Promise.reject(new Error('Service workers are blocked'))),
    ).resolves.toBeUndefined()
    expect(error).toHaveBeenCalledOnce()
  })

  it('resolves when the worker never finishes starting, once the time limit passes (#94 round 1)', async () => {
    vi.useFakeTimers()
    // The limit main.ts uses: it gives none.
    const error = vi.spyOn(console, 'error').mockImplementation(() => {})
    let settled = false
    const started = startLiveMocksOrContinue(() => new Promise<void>(() => {})).then(() => {
      settled = true
    })

    await vi.advanceTimersByTimeAsync(liveStartTimeoutMs - 1)
    expect(settled).toBe(false)
    await vi.advanceTimersByTimeAsync(1)
    await started
    expect(settled).toBe(true)
    expect(error).toHaveBeenCalledOnce()
  })

  it('starts the live mocks when the worker can start', async () => {
    const start = vi.fn(() => Promise.resolve())
    await startLiveMocksOrContinue(start)
    expect(start).toHaveBeenCalledOnce()
  })
})

describe('isLiveMocked (the sample-data banner, SPEC 6.3)', () => {
  const list = {
    endpoints: ['GET /api/platform/organisations'],
    wholeResources: [
      { path: '/api/users', notFinished: ['users'], endpoints: ['GET /api/users/{id}'] },
    ],
  }

  it('is true for a listed endpoint, and for one listed under a whole resource', () => {
    expect(isLiveMocked('GET /api/platform/organisations', list)).toBe(true)
    expect(isLiveMocked('GET /api/users/{userId}', list)).toBe(true)
  })

  it('is false for another method or an endpoint not listed', () => {
    expect(isLiveMocked('POST /api/platform/organisations', list)).toBe(false)
    expect(isLiveMocked('GET /api/health', list)).toBe(false)
  })
})
