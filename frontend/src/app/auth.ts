import type { Pinia } from 'pinia'
import type { Router } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { installAuth } from '@/shared/api/http'

/**
 * Connects the HTTP client to the auth store: the token on every request, one refresh on a 401, and the
 * login page when the session has ended. Then restores a session from the refresh-token cookie, in the
 * background, so the first page is not held up while the API wakes.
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
  })
  // No session (a first visit) is not an error; an unreachable API shows on the page that needs it.
  void auth.restoreSession().catch(() => false)
}
