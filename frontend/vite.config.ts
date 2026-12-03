import { fileURLToPath, URL } from 'node:url'

import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vite'

// The dev server forwards /api (including the SignalR hubs under /api/hubs) to the local API,
// the same way Nginx does in production, so the app always calls its own origin (SPEC 11.1).
const apiTarget = process.env.API_PROXY_TARGET ?? 'http://localhost:5089'

export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    proxy: {
      '/api': { target: apiTarget, ws: true },
    },
  },
})
