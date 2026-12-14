import { fileURLToPath, URL } from 'node:url'

import vue from '@vitejs/plugin-vue'
import { msw } from 'msw/vite'
import { defineConfig, loadEnv, type Plugin } from 'vite'

import { listedEndpoints } from './src/mocks/live/list'
import { defaultContactEmail, defaultName, tagline } from './src/shared/brandDefaults'

// The page's own title and description are there before any script runs, so the build writes them in.
const brandInPage = (name: string): Plugin => ({
  name: 'brand-in-page',
  transformIndexHtml: (html) =>
    html.replace(/%BRAND_NAME%/g, name).replace(/%BRAND_TAGLINE%/g, tagline),
})

export default defineConfig(({ mode }) => {
  // Mock mode (SPEC 6.3): `npm run dev:mock` (mode "mock") or VITE_USE_MOCK=true.
  const env = loadEnv(mode, process.cwd(), 'VITE_')
  const useMock = mode === 'mock' || env.VITE_USE_MOCK === 'true'
  // Live mocking (SPEC 6.3): outside mock mode, MSW answers only the endpoints on the live mock list.
  const liveMocks = !useMock && listedEndpoints().length > 0

  // src/shared/brand.ts
  const brandName = env.VITE_BRAND_NAME || defaultName

  // The dev server forwards /api (including the SignalR hubs under /api/hubs) to the local API,
  // the same way Nginx does in production, so the app always calls its own origin (SPEC 11.1).
  const apiTarget = process.env.API_PROXY_TARGET ?? 'http://localhost:5089'

  return {
    // In mock mode, and in a live build while the live mock list has entries, the MSW plugin serves the
    // service worker script (and emits it in the build). Otherwise it is not loaded, so the build
    // contains no worker and no MSW code.
    plugins: [
      vue(),
      brandInPage(brandName),
      ...(useMock || liveMocks ? [msw({ mode: 'worker-only' })] : []),
    ],
    // Always defined, so the flag is a build-time constant and a normal build drops the mock code.
    // (.env.* files are git-ignored for secrets, so mock mode sets the flag here, not in .env.mock.)
    define: {
      'import.meta.env.VITE_BRAND_NAME': JSON.stringify(brandName),
      'import.meta.env.VITE_CONTACT_EMAIL': JSON.stringify(
        env.VITE_CONTACT_EMAIL || defaultContactEmail,
      ),
      'import.meta.env.VITE_USE_MOCK': JSON.stringify(useMock ? 'true' : 'false'),
      'import.meta.env.VITE_LIVE_MOCKS': JSON.stringify(liveMocks ? 'true' : 'false'),
    },
    // The licences of the packages in the bundle, fonts and icons included, served beside the app: they ask for it.
    build: { license: { fileName: 'third-party-licences.txt' } },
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
