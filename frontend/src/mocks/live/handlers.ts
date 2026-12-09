import type { HttpHandler } from 'msw'

import { organisationHandlers } from '../organisations'

/**
 * The module handlers that may answer on the live site: those of the screens' contracts (SPEC 7.2). The
 * live site starts only the ones whose endpoint is on the list (`liveHandlers`). Auth and the mock-only
 * accounts are never here, so they are not in the live build.
 */
export const liveCandidateHandlers: HttpHandler[] = [...organisationHandlers]
