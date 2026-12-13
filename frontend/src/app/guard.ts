import type { Router } from 'vue-router'

import { allows, visibleMenu } from './menu'

export interface RouteAccess {
  /** Settles when the session restore at page load has finished (signed in or not). */
  restored(): Promise<unknown>
  isSignedIn(): boolean
  hasPermission(code: string): boolean
  /** Signed in with a temporary password that must be changed first (FR-A1). */
  mustChangePassword(): boolean
}

/**
 * SPEC 6.3: a page needs a signed-in user with its permissions (allows in menu.ts); otherwise the login page (with the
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
    // FR-A1: until the temporary password is changed, the API refuses every page's data, so the profile page,
    // where it is changed, is the only one shown.
    if (access.mustChangePassword() && to.name !== 'profile') {
      return { name: 'profile' }
    }
    const has = (code: string) => access.hasPermission(code)
    if (!allows(to.meta.permissions ?? [], has)) {
      // The dashboard is where sign-in, the login page and the error pages lead, and an organisation's own role may
      // leave it out: that user starts on their first menu entry, or on the profile when they have none.
      if (to.name === 'dashboard')
        return { name: visibleMenu(has)[0]?.entries[0]?.key ?? 'profile' }
      return { name: 'forbidden' }
    }
    return true
  })
}
