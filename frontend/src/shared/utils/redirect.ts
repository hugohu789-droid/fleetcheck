import type { Router } from 'vue-router'

/**
 * The `redirect` query of the login page as a path inside this app, or null. The value must be an absolute
 * path that the router resolves to a page behind sign-in. Anything else (another site, `//host`, a
 * backslash or tab trick, an unknown path) resolves to the public not-found route and is refused, as are
 * the login and error pages, so the value cannot send the user away or into a loop. The result is the
 * router's own normalised path, and router.push stays in this app (the History API cannot change origin).
 */
export function safeRedirect(value: unknown, router: Router): string | null {
  if (typeof value !== 'string' || !value.startsWith('/')) {
    return null
  }
  const target = router.resolve(value)
  return target.meta.public ? null : target.fullPath
}
