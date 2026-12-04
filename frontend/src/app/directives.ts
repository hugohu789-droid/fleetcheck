import type { Pinia } from 'pinia'
import type { Plugin } from 'vue'

import { useAuthStore } from '@/modules/auth'
import { createPermissionDirective } from '@/shared/directives/permission'

/** The app's global directives, as a plugin for main.ts and the tests: v-permission, for the signed-in user. */
export function appDirectives(pinia: Pinia): Plugin {
  return {
    install(app) {
      const auth = useAuthStore(pinia)
      app.directive(
        'permission',
        createPermissionDirective((code) => auth.hasPermission(code)),
      )
    },
  }
}
