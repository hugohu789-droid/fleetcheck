interface UnhandledDefaults {
  warn(): void
  error(): void
}

/**
 * In mock mode there is no API behind /api, so an /api request without a handler is a missing
 * mock: report it as an error in the console. Anything else (Vite modules, assets) passes through.
 */
export function reportUnhandledApiRequest(url: string, defaults: UnhandledDefaults) {
  if (new URL(url).pathname.startsWith('/api/')) {
    defaults.error()
  }
}
