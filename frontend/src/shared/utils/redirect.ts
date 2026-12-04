import type { Router } from 'vue-router'

/**
 * The `redirect` query of the login page as a path inside this app, or null. Two checks:
 * - The value must start with `/`, which refuses another site (`https:`), `javascript:` and a relative or
 *   encoded start (`%2F%2F...`).
 * - The router must resolve it to a page behind sign-in. `//host`, a backslash or tab trick, an encoded
 *   path and any unknown path resolve to the public not-found route and are refused, as are the login and
 *   error pages, so the value cannot loop.
 * The result is the router's own path for a route of this app; vue-router puts this site's protocol and
 * host in front of it when it navigates.
 */
export function safeRedirect(value: unknown, router: Router): string | null {
  if (typeof value !== 'string' || !value.startsWith('/')) {
    return null
  }
  const target = router.resolve(value)
  return target.meta.public ? null : target.fullPath
}
