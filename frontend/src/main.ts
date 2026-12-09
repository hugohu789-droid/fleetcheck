// Fonts are bundled with the app, not loaded from a font CDN (docs/design-system.md, section 3).
import '@fontsource-variable/inter'
import '@fontsource/jetbrains-mono'
import './app/theme.css'

import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { createApp } from 'vue'

import App from './App.vue'
import { setupAuth } from './app/auth'
import { appDirectives } from './app/directives'
import { createAppI18n } from './app/i18n'
import { createAppRouter } from './app/router'

async function bootstrap() {
  // The worker must be running before the first API call. The flag is checked here directly (not
  // through shared/config) so the bundler sees a constant and drops the MSW import in normal builds.
  if (import.meta.env.VITE_USE_MOCK === 'true') {
    const { startMockWorker } = await import('./mocks/browser')
    await startMockWorker()
  } else if (import.meta.env.VITE_LIVE_MOCKS === 'true') {
    // The live site mocks only the endpoints on the list (SPEC 6.3); the flag is set by vite.config.ts
    // from that list, so a live build with nothing listed has no MSW code.
    const { startLiveMocksOrContinue } = await import('./mocks/live/start')
    await startLiveMocksOrContinue()
  } else {
    // Nothing is mocked: remove the worker an earlier build registered. Not awaited: the MSW worker
    // passes through every request of a page that has not started MSW, as this one has not.
    const { removeMockWorker } = await import('./mocks/live/worker')
    void removeMockWorker(navigator.serviceWorker)
  }

  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)

  const router = createAppRouter()
  setupAuth(pinia, router)

  createApp(App).use(pinia).use(router).use(createAppI18n()).use(appDirectives(pinia)).mount('#app')
}

void bootstrap()
