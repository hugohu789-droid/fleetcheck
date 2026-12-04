import type { Router } from 'vue-router'

import { allows } from './menu'

export interface RouteAccess {
  /** Settles when the session restore at page load has finished (signed in or not). */
  restored(): Promise<unknown>
  isSignedIn(): boolean
  hasPermission(code: string): boolean
}

/**
 * SPEC 6.3: a page needs a signed-in user with one of its permissions; otherwise the login page (with the
 * page to come back to) or /403. This only decides what the UI shows; the API checks every request.
 */
export function installRouteGuard(router: Router, access: RouteAccess) {
  return router.beforeEach(async (to) => {
    if (to.meta.public) {
      // A signed-in user has nothing to do on the login page. Not waiting for the restore here: the
      // login page must show at once, with its wake-up note, while the API wakes.
      return to.name === 'login' && access.isSignedIn() ? { name: 'dashboard' } : true
    }
    // After a reload the session comes back from the cookie; until then nobody is signed in yet.
    await access.restored()
    if (!access.isSignedIn()) {
      return { name: 'login', query: to.fullPath === '/' ? {} : { redirect: to.fullPath } }
    }
    if (!allows(to.meta.permissions ?? [], (code) => access.hasPermission(code))) {
      return { name: 'forbidden' }
    }
    return true
  })
}
