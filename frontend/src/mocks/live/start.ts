import type { HttpHandler } from 'msw'

import type { Endpoint } from './endpoints'
import { parseEndpoint, sameEndpoint } from './endpoints'
import { liveCandidateHandlers } from './handlers'
import type { LiveMockList } from './list'
import { listedEndpoints, liveMockList } from './list'
import { workerScript } from './worker'

/** The endpoint an MSW HTTP handler answers. */
export function handlerEndpoint(handler: HttpHandler): Endpoint {
  const { method, path } = handler.info
  if (typeof method !== 'string' || typeof path !== 'string') {
    throw new Error(`A live handler needs a fixed method and path: ${handler.info.header}`)
  }
  return parseEndpoint(`${method} ${path}`)
}

/** The handlers the live site starts: those for the endpoints on the list, and no others. */
export function liveHandlers(
  candidates: HttpHandler[] = liveCandidateHandlers,
  list: LiveMockList = liveMockList,
): HttpHandler[] {
  const listed = listedEndpoints(list).map(parseEndpoint)
  return candidates.filter((h) => listed.some((l) => sameEndpoint(l, handlerEndpoint(h))))
}

/**
 * Starts MSW on the live site for the listed endpoints only. Any other request, auth included, is not
 * handled here and goes to the server.
 */
export async function startLiveMocks() {
  const { setupWorker } = await import('msw/browser')
  await setupWorker(...liveHandlers()).start({
    serviceWorker: { url: workerScript },
    onUnhandledFrame: 'bypass',
    quiet: true,
  })
}

/** How long the live mocks may take to start before the app mounts without them. */
export const liveStartTimeoutMs = 5000

/**
 * Starts the live mocks without ever stopping the app from mounting. Where the service worker cannot
 * register (a browser policy, a browser without service workers, or a failed start), or does not finish
 * starting in time (MSW waits without a limit for the worker to activate and answer, so a worker whose
 * install fails would leave the start pending for ever), the app still mounts: the listed calls then
 * reach the server (until a worker that was only slow activates and answers them after all), and the page
 * shows its error state for an endpoint not built yet, instead of the visitor getting a blank page (#90 and
 * #94 round 1).
 */
export async function startLiveMocksOrContinue(
  start: () => Promise<void> = startLiveMocks,
  timeoutMs = liveStartTimeoutMs,
) {
  let timer: ReturnType<typeof setTimeout> | undefined
  const timedOut = new Promise<never>((_, reject) => {
    timer = setTimeout(() => reject(new Error(`Not started within ${timeoutMs} ms`)), timeoutMs)
  })
  try {
    await Promise.race([start(), timedOut])
  } catch (error) {
    console.error('Sample data could not be started; calls go to the server.', error)
  } finally {
    clearTimeout(timer)
  }
}
