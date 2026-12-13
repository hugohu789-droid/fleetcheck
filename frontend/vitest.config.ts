import { fileURLToPath } from 'node:url'

import { configDefaults, defineConfig, mergeConfig } from 'vitest/config'

import viteConfig from './vite.config'

export default defineConfig((configEnv) =>
  mergeConfig(viteConfig(configEnv), {
    test: {
      environment: 'jsdom',
      include: ['src/**/*.spec.ts'],
      exclude: [...configDefaults.exclude],
      root: fileURLToPath(new URL('./', import.meta.url)),
      // Longer than the 10 seconds a test waits for a page to load (pageLoad in openApp.ts).
      testTimeout: 20_000,
      setupFiles: ['src/shared/testing/setup.ts'],
    },
  }),
)
