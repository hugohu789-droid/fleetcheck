import type { HttpHandler } from 'msw'

import { authHandlers } from './auth'
import { healthHandlers } from './health'
import { liveCandidateHandlers } from './live/handlers'

/**
 * Every MSW handler, one per API call. CLAUDE.md: each new API call adds its handler here
 * (from a file per module in src/mocks), typed with the same generated API types, so mock mode
 * keeps working. The handlers that may also answer on the live site are in live/handlers.ts.
 */
export const handlers: HttpHandler[] = [
  ...healthHandlers,
  ...authHandlers,
  ...liveCandidateHandlers,
]
