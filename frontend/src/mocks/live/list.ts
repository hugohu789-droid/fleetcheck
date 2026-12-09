/**
 * The endpoints MSW answers on the live site (SPEC 6.3, "Mocked calls on the live site"), each as
 * "METHOD /path" with the path as SPEC 7.2 writes it (`{id}` for a parameter).
 *
 * - `endpoints`: endpoints not built yet. An API task that builds one removes it here; the test against
 *   `backend/openapi.json` (tests/liveMocks.spec.ts) fails until it does.
 * - `wholeResources`: a resource only partly built (some endpoints built, others only in a contract, or
 *   built ones a contract extends). Every endpoint of its contract is listed, built ones included, so a
 *   page never mixes the server's data with sample data. `notFinished` names what is still to build;
 *   only its API task, once all of it is built, removes the resource.
 *
 * Auth endpoints (`/api/auth/...`) are never listed. Any request not listed goes to the server. When both
 * lists are empty, the live build has no MSW and removes the worker an earlier build registered.
 *
 * This file imports nothing: `vite.config.ts` reads it to decide whether the live build includes MSW.
 */
export interface LiveMockList {
  endpoints: string[]
  wholeResources: WholeResource[]
}

export interface WholeResource {
  /** The resource's path, such as `/api/users`; every listed endpoint is it or below it. */
  path: string
  /** What its API task still has to build: endpoints, and fields, filters or sort a contract adds. */
  notFinished: string[]
  /** Every endpoint its contract names, built or not. */
  endpoints: string[]
}

export const liveMockList: LiveMockList = {
  endpoints: [
    // Organisations (SPEC 7.2), until the Organisation management API task builds them.
    'GET /api/platform/organisations',
    'GET /api/platform/organisations/{organisationId}',
  ],
  wholeResources: [],
}

/** Every endpoint on the list, whole resources included. */
export function listedEndpoints(list: LiveMockList = liveMockList): string[] {
  return [...list.endpoints, ...list.wholeResources.flatMap((r) => r.endpoints)]
}
