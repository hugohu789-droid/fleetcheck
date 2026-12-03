import pluginVitest from '@vitest/eslint-plugin'
import skipFormatting from '@vue/eslint-config-prettier/skip-formatting'
import { defineConfigWithVueTs, vueTsConfigs } from '@vue/eslint-config-typescript'
import { globalIgnores } from 'eslint/config'
import pluginVue from 'eslint-plugin-vue'

export default defineConfigWithVueTs(
  { name: 'app/files-to-lint', files: ['**/*.{ts,mts,vue}'] },
  // schema.d.ts is generated from backend/openapi.json (npm run api:types).
  globalIgnores(['**/dist/**', '**/coverage/**', 'src/shared/api/schema.d.ts']),
  pluginVue.configs['flat/recommended'],
  // Includes @typescript-eslint/no-explicit-any as an error (CLAUDE.md: no `any` unless commented).
  vueTsConfigs.recommended,
  { ...pluginVitest.configs.recommended, files: ['src/**/*.spec.ts'] },
  // Formatting is Prettier's job; this turns off ESLint rules that would conflict with it.
  skipFormatting,
)
