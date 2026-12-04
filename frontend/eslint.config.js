import { readdirSync } from 'node:fs'

import pluginVitest from '@vitest/eslint-plugin'
import skipFormatting from '@vue/eslint-config-prettier/skip-formatting'
import { defineConfigWithVueTs, vueTsConfigs } from '@vue/eslint-config-typescript'
import { globalIgnores } from 'eslint/config'
import pluginVue from 'eslint-plugin-vue'
import pluginVueA11y from 'eslint-plugin-vuejs-accessibility'

// The rules below enforce docs/frontend.md; each message says what to do instead.

const axiosOnlyInSharedApi = {
  name: 'axios',
  message:
    'Only src/shared/api imports axios. Use the shared `http` client from a module api/ function (docs/frontend.md).',
}

// One entry per feature module, read from src/modules when ESLint starts, so a new module is
// covered without editing this file. A module may import another module only through its index
// (`@/modules/vehicles`), never a path inside it, and its own files through relative paths that
// stay inside it. no-restricted-imports matches the import text, not the resolved file, so a
// relative path that climbs two levels (`../../`) is treated as leaving the module: module folders
// are one level deep (pages/, components/, api/, ...), and `../` already reaches the module root.
const modules = readdirSync(new URL('./src/modules', import.meta.url), { withFileTypes: true })
  .filter((entry) => entry.isDirectory())
  .map((entry) => entry.name)

const moduleBoundaries = modules.map((module) => ({
  name: `app/module-boundary/${module}`,
  files: [`src/modules/${module}/**/*.{ts,vue}`],
  rules: {
    'no-restricted-imports': [
      'error',
      {
        paths: [axiosOnlyInSharedApi],
        patterns: [
          {
            regex: `^@/modules/(?!${module}(/|$))[^/]+/`,
            message: `A module imports another module only through its index (@/modules/<name>), never its internals (docs/frontend.md).`,
          },
          {
            regex: '^(\\.\\./){2,}',
            message: `This relative path leaves the module. Import shared code from @/shared, another module through @/modules/<name> (docs/frontend.md).`,
          },
        ],
      },
    ],
  },
}))

const storageMessage =
  'Tokens stay in memory (docs/frontend.md, SPEC 6.3). Application code does not use web storage; a store that must survive a reload uses pinia-plugin-persistedstate and goes on its allow-list in eslint.config.js.'

export default defineConfigWithVueTs(
  { name: 'app/files-to-lint', files: ['**/*.{ts,mts,vue}'] },
  // schema.d.ts is generated from backend/openapi.json (npm run api:types).
  globalIgnores([
    '**/dist/**',
    '**/coverage/**',
    'src/shared/api/schema.d.ts',
    // Playwright output (npm run screenshots).
    'test-results/**',
    'playwright-report/**',
  ]),
  pluginVue.configs['flat/recommended'],
  vueTsConfigs.recommended,
  // Labels, alt text, valid ARIA, keyboard handlers. Checks native elements only, not inside
  // Naive UI components.
  pluginVueA11y.configs['flat/recommended'],
  {
    name: 'app/standards',
    files: ['src/**/*.{ts,vue}'],
    rules: {
      // Also in vueTsConfigs.recommended; stated here so it cannot be lost with a preset change.
      '@typescript-eslint/no-explicit-any': 'error',
      'vue/no-v-html': 'error',
      'no-restricted-imports': ['error', { paths: [axiosOnlyInSharedApi] }],
    },
  },
  {
    name: 'app/axios-allowed',
    files: ['src/shared/api/**/*.ts'],
    rules: { 'no-restricted-imports': 'off' },
  },
  ...moduleBoundaries,
  {
    name: 'app/no-web-storage',
    files: ['src/**/*.{ts,vue}'],
    // Tests may read storage to check what the persisted theme store wrote.
    ignores: ['src/**/*.spec.ts', 'src/shared/testing/**'],
    rules: {
      'no-restricted-globals': [
        'error',
        { name: 'localStorage', message: storageMessage },
        { name: 'sessionStorage', message: storageMessage },
      ],
      'no-restricted-properties': [
        'error',
        ...['window', 'globalThis', 'self'].flatMap((object) =>
          ['localStorage', 'sessionStorage'].map((property) => ({
            object,
            property,
            message: storageMessage,
          })),
        ),
      ],
      // pinia-plugin-persistedstate writes a store to localStorage when it has a `persist` option.
      'no-restricted-syntax': [
        'error',
        {
          selector: "CallExpression[callee.name='defineStore'] Property[key.name='persist']",
          message: storageMessage,
        },
      ],
    },
  },
  {
    // Persisted-store allow-list: the theme preference only (SPEC 6.1 also allows settings).
    name: 'app/persisted-stores',
    files: ['src/app/theme.ts'],
    rules: { 'no-restricted-syntax': 'off' },
  },
  { ...pluginVitest.configs.recommended, files: ['src/**/*.spec.ts'] },
  // Formatting is Prettier's job; this turns off ESLint rules that would conflict with it.
  skipFormatting,
)
