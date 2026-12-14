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
import { startMocks } from './mocks/start'

async function bootstrap() {
  await startMocks()

  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)

  const router = createAppRouter()
  setupAuth(pinia, router)

  createApp(App).use(pinia).use(router).use(createAppI18n()).use(appDirectives(pinia)).mount('#app')
}

void bootstrap()
