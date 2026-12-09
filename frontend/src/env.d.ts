/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** "true" serves API responses from MSW mock handlers instead of the real API (SPEC 6.3). */
  readonly VITE_USE_MOCK?: string
  /** "true" in a live build whose mock list (src/mocks/live/list.ts) is not empty; set by vite.config.ts. */
  readonly VITE_LIVE_MOCKS?: string
  /** Base URL of the API. Empty (the default) means the app's own origin, which forwards /api (SPEC 11.1). */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
