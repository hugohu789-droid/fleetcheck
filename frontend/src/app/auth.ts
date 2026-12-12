import type { Pinia } from 'pinia'
import type { Router } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { installAuth } from '@/shared/api/http'

import { installRouteGuard } from './guard'

/**
 * Connects the HTTP client to the auth store: the token on every request, one refresh on a 401, and the
 * login page when the session has ended. Then restores a session from the refresh-token cookie, and
 * installs the route guard, which waits for that restore before deciding about a page behind sign-in.
 */
export function setupAuth(pinia: Pinia, router: Router) {
  const auth = useAuthStore(pinia)
  installAuth({
    accessToken: () => auth.accessToken,
    refresh: () => auth.refresh(),
    sessionEnded: () => {
      auth.clear()
      void router.push({ name: 'login' })
    },
    // A mark set while signed in (an Org Admin's reset): to the profile page, where it is changed (FR-A1).
    passwordChangeRequired: () => {
      auth.passwordChangeRequired()
      void router.push({ name: 'profile' })
    },
  })
  // No session (a first visit) is not an error; an unreachable API shows on the page that needs it.
  const restored = auth.restoreSession().catch(() => false)
  installRouteGuard(router, {
    restored: () => restored,
    isSignedIn: () => auth.isSignedIn,
    hasPermission: (code) => auth.hasPermission(code),
    mustChangePassword: () => auth.mustChangePassword,
  })
}
