import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { createApp } from 'vue'

import App from './App.vue'
import { createAppI18n } from './app/i18n'
import { createAppRouter } from './app/router'

const pinia = createPinia()
pinia.use(piniaPluginPersistedstate)

createApp(App).use(pinia).use(createAppRouter()).use(createAppI18n()).mount('#app')
