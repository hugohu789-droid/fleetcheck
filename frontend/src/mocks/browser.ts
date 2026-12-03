import { setupWorker } from 'msw/browser'

import { handlers } from './handlers'
import { reportUnhandledApiRequest } from './unhandled'

/** Starts the MSW service worker. Imported only in mock mode (see main.ts). */
export async function startMockWorker() {
  await setupWorker(...handlers).start({
    // MSW 3 reports unhandled "frames": HTTP requests and WebSocket connections. An HTTP
    // frame carries its request in frame.data.
    onUnhandledFrame({ frame, defaults }) {
      const data: unknown = frame.data
      if (
        frame.protocol === 'http' &&
        typeof data === 'object' &&
        data !== null &&
        'request' in data &&
        data.request instanceof Request
      ) {
        reportUnhandledApiRequest(data.request.url, defaults)
      }
    },
  })
}
