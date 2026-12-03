/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** "true" serves API responses from MSW mock handlers instead of the real API (SPEC 6.3). */
  readonly VITE_USE_MOCK?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
