import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { createApp } from 'vue'

import App from './App.vue'
import { setupAuth } from './app/auth'
import { createAppI18n } from './app/i18n'
import { createAppRouter } from './app/router'
import { useAuthStore } from './modules/auth'
import { createPermissionDirective } from './shared/directives/permission'

async function bootstrap() {
  // The worker must be running before the first API call. The flag is checked here directly (not
  // through shared/config) so the bundler sees a constant and drops the MSW import in normal builds.
  if (import.meta.env.VITE_USE_MOCK === 'true') {
    const { startMockWorker } = await import('./mocks/browser')
    await startMockWorker()
  }

  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)

  const router = createAppRouter()
  setupAuth(pinia, router)

  const auth = useAuthStore(pinia)
  createApp(App)
    .use(pinia)
    .use(router)
    .use(createAppI18n())
    .directive(
      'permission',
      createPermissionDirective((code) => auth.hasPermission(code)),
    )
    .mount('#app')
}

void bootstrap()
