import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { createApp } from 'vue'

import App from './App.vue'
import { setupAuth } from './app/auth'
import { createAppI18n } from './app/i18n'
import { createAppRouter } from './app/router'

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

  createApp(App).use(pinia).use(router).use(createAppI18n()).mount('#app')
}

void bootstrap()
