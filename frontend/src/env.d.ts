/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** "true" serves API responses from MSW mock handlers instead of the real API (SPEC 6.3). */
  readonly VITE_USE_MOCK?: string
  /** Base URL of the API. Empty (the default) means the app's own origin, which forwards /api (SPEC 11.1). */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
