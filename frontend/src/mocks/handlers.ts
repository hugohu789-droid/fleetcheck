import type { HttpHandler } from 'msw'

import { authHandlers } from './auth'
import { healthHandlers } from './health'

/**
 * Every MSW handler, one per API call. CLAUDE.md: each new API call adds its handler here
 * (from a file per module in src/mocks), typed with the same generated API types, so mock mode
 * keeps working.
 */
export const handlers: HttpHandler[] = [...healthHandlers, ...authHandlers]
