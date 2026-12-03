import { fileURLToPath, URL } from 'node:url'

import vue from '@vitejs/plugin-vue'
import { msw } from 'msw/vite'
import { defineConfig, loadEnv } from 'vite'

export default defineConfig(({ mode }) => {
  // Mock mode (SPEC 6.3): `npm run dev:mock` (mode "mock") or VITE_USE_MOCK=true.
  const env = loadEnv(mode, process.cwd(), 'VITE_')
  const useMock = mode === 'mock' || env.VITE_USE_MOCK === 'true'

  // The dev server forwards /api (including the SignalR hubs under /api/hubs) to the local API,
  // the same way Nginx does in production, so the app always calls its own origin (SPEC 11.1).
  const apiTarget = process.env.API_PROXY_TARGET ?? 'http://localhost:5089'

  return {
    // In mock mode the MSW plugin serves the service worker script (and emits it in a mock
    // build). It is not loaded otherwise, so a normal build contains no worker and no MSW code.
    plugins: [vue(), ...(useMock ? [msw({ mode: 'worker-only' })] : [])],
    // Always defined, so the flag is a build-time constant and a normal build drops the mock code.
    // (.env.* files are git-ignored for secrets, so mock mode sets the flag here, not in .env.mock.)
    define: { 'import.meta.env.VITE_USE_MOCK': JSON.stringify(useMock ? 'true' : 'false') },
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
  }
})
