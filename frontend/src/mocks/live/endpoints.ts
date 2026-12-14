import type { LiveMockList } from './list'
import { listedEndpoints, liveMockList } from './list'

/** An endpoint as "METHOD /path", split into its method and path segments. */
export interface Endpoint {
  method: string
  segments: string[]
}

const parameter = /^(\{[^/{}]+\}|:[^/]+)$/

/**
 * Parses "METHOD /path". A path parameter may be written as SPEC and OpenAPI write it (`{id}`) or as
 * MSW does (`:id`); both become "a parameter", so the name does not matter.
 */
export function parseEndpoint(text: string): Endpoint {
  const [method, path, ...rest] = text.trim().split(/\s+/)
  if (!method || !path || rest.length > 0 || !path.startsWith('/')) {
    throw new Error(`Not "METHOD /path": ${text}`)
  }
  return { method: method.toUpperCase(), segments: segmentsOf(path) }
}

function segmentsOf(path: string) {
  return path
    .replace(/\/+$/, '')
    .split('/')
    .filter((s) => s !== '')
    .map((s) => (parameter.test(s) ? '{}' : s))
}

/**
 * The same endpoint: the same method, and the same path segment by segment, where a parameter matches
 * only a parameter. So `GET /api/users/{id}` is not `PUT /api/users/{id}`, and `{id}` does not match a
 * fixed segment such as `me` (#88 design round 2).
 */
export function sameEndpoint(a: Endpoint, b: Endpoint) {
  return (
    a.method === b.method &&
    a.segments.length === b.segments.length &&
    a.segments.every((s, i) => s === b.segments[i])
  )
}

/**
 * True when MSW's handler for `pattern` would answer `endpoint` in the browser: there a parameter matches any segment,
 * a fixed one such as `me` too.
 */
function answers(pattern: Endpoint, endpoint: Endpoint) {
  return (
    pattern.method === endpoint.method &&
    pattern.segments.length === endpoint.segments.length &&
    pattern.segments.every((s, i) => s === '{}' || s === endpoint.segments[i])
  )
}

/** True when `endpoint` is the resource at `path` or below it (by segment). */
export function underResource(endpoint: Endpoint, path: string) {
  const resource = segmentsOf(path)
  return resource.every((s, i) => endpoint.segments[i] === s)
}

const show = (e: Endpoint) => `${e.method} /${e.segments.join('/')}`

/** Every operation of an OpenAPI document, as endpoints. */
export function openApiEndpoints(document: { paths: Record<string, object> }): Endpoint[] {
  const methods = ['get', 'put', 'post', 'delete', 'patch', 'head', 'options']
  return Object.entries(document.paths).flatMap(([path, item]) =>
    Object.keys(item)
      .filter((key) => methods.includes(key))
      .map((method) => parseEndpoint(`${method} ${path}`)),
  )
}

/**
 * What is wrong with the list itself: an entry that does not parse, an auth endpoint, an entry listed
 * twice, or a whole resource with an endpoint outside its path, nothing left to build, or an endpoint still to
 * build that it does not list.
 */
export function listProblems(list: LiveMockList): string[] {
  const problems: string[] = []
  const seen: Endpoint[] = []
  for (const text of listedEndpoints(list)) {
    let endpoint: Endpoint
    try {
      endpoint = parseEndpoint(text)
    } catch {
      problems.push(`not "METHOD /path": ${text}`)
      continue
    }
    if (underResource(endpoint, '/api/auth')) {
      problems.push(`auth endpoints are never mocked on the live site: ${text}`)
    }
    if (seen.some((e) => sameEndpoint(e, endpoint))) {
      problems.push(`listed twice: ${text}`)
    }
    seen.push(endpoint)
  }
  for (const resource of list.wholeResources) {
    if (resource.notFinished.length === 0) {
      problems.push(`${resource.path} is listed whole but names nothing still to build`)
    }
    const listed = resource.endpoints.map(parseEndpoint)
    for (const text of resource.notFinished.filter((n) => /^[A-Z]+ \//.test(n))) {
      if (!listed.some((l) => sameEndpoint(l, parseEndpoint(text)))) {
        problems.push(`still to build under ${resource.path} but not listed: ${text}`)
      }
    }
    for (const text of resource.endpoints) {
      if (!underResource(parseEndpoint(text), resource.path)) {
        problems.push(`${text} is not under ${resource.path}`)
      }
    }
  }
  return problems
}

/**
 * The list against the built API (`backend/openapi.json`):
 * - a listed endpoint that is built is stale, unless its resource is listed whole;
 * - a built endpoint under a resource listed whole that is not listed would reach the server while the
 *   rest of the resource is mocked;
 * - a built, unlisted endpoint that a listed one's parameter also matches (`/api/users/me` for `/api/users/{id}`)
 *   would be mocked.
 */
export function openApiProblems(list: LiveMockList, built: Endpoint[]): string[] {
  const problems: string[] = []
  for (const text of list.endpoints) {
    const endpoint = parseEndpoint(text)
    if (built.some((b) => sameEndpoint(b, endpoint))) {
      problems.push(`built, so no longer mocked: ${text}`)
    }
  }
  const all = listedEndpoints(list).map(parseEndpoint)
  for (const b of built.filter((e) => !all.some((l) => sameEndpoint(l, e)))) {
    if (all.some((l) => answers(l, b))) {
      problems.push(`built, but a listed endpoint would answer it: ${show(b)}`)
    }
  }
  for (const resource of list.wholeResources) {
    const listed = resource.endpoints.map(parseEndpoint)
    for (const b of built.filter((e) => underResource(e, resource.path))) {
      if (!listed.some((l) => sameEndpoint(l, b))) {
        problems.push(`built under ${resource.path} but not listed: ${show(b)}`)
      }
    }
  }
  return problems
}

/**
 * The handlers the live site starts against the list: each listed endpoint has exactly one handler, and
 * no handler answers an endpoint that is not listed.
 */
export function liveHandlerProblems(list: LiveMockList, handlers: Endpoint[]): string[] {
  const problems: string[] = []
  const listed = listedEndpoints(list).map(parseEndpoint)
  for (const l of listed) {
    const count = handlers.filter((h) => sameEndpoint(h, l)).length
    if (count !== 1) {
      problems.push(`${show(l)} has ${count} live handlers, not 1`)
    }
  }
  for (const h of handlers) {
    if (!listed.some((l) => sameEndpoint(l, h))) {
      problems.push(`live handler for an endpoint not on the list: ${show(h)}`)
    }
  }
  return problems
}

/** True when `endpoint` ("METHOD /path") is on the live mock list, so MSW answers it on the live site. */
export function isLiveMocked(endpoint: string, list: LiveMockList = liveMockList): boolean {
  const wanted = parseEndpoint(endpoint)
  return listedEndpoints(list).some((l) => sameEndpoint(parseEndpoint(l), wanted))
}
