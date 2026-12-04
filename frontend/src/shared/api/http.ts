import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios'

/**
 * The HTTP client for the FleetCheck API. Every API call goes through it. By default it calls the
 * app's own origin, where Nginx (production) or the Vite dev server forwards /api to the back end,
 * so there is no CORS and the refresh-token cookie can stay SameSite=Strict (SPEC 11.1).
 */
export const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? '',
  timeout: 15_000,
})

/**
 * What the client needs from the auth store, given by installAuth. The client cannot import the store:
 * the store's own API calls go through this client.
 */
export interface AuthHandlers {
  /** The access token in memory, or null when signed out. */
  accessToken(): string | null
  /** Gets a new access token with the refresh-token cookie; resolves to false when that is refused. */
  refresh(): Promise<boolean>
  /** Called when a refresh is refused: the session has ended. */
  sessionEnded(): void
}

// Auth calls that must not trigger a refresh: a 401 there means wrong credentials or no session,
// and refreshing after a refused refresh would loop.
const noRefreshPaths = ['/api/auth/login', '/api/auth/refresh']

interface RetriedConfig extends InternalAxiosRequestConfig {
  _retried?: boolean
}

let installed: { request: number; response: number } | null = null

/**
 * Adds the access token to every request and, on a 401, refreshes once and retries (SPEC 6.3). Requests
 * that fail while a refresh is running wait for that same refresh instead of starting their own, so the
 * refresh token is rotated once, not once per request: the API treats a second use of a rotated token
 * as theft and ends the session.
 */
export function installAuth(handlers: AuthHandlers) {
  uninstallAuth()
  let refreshing: Promise<boolean> | null = null

  const request = http.interceptors.request.use(async (config) => {
    // SPEC 6.3: a request started while a refresh runs waits for it, so it goes out with the new token
    // instead of failing with the old one and asking for another refresh.
    if (refreshing && !noRefreshPaths.includes(config.url ?? '')) {
      await refreshing.catch(() => false)
    }
    const token = handlers.accessToken()
    if (token) {
      config.headers.set('Authorization', `Bearer ${token}`)
    }
    return config
  })

  const response = http.interceptors.response.use(undefined, async (error: unknown) => {
    if (!(error instanceof AxiosError) || error.response?.status !== 401) {
      throw error
    }
    const config = error.config as RetriedConfig | undefined
    if (!config || config._retried || noRefreshPaths.includes(config.url ?? '')) {
      throw error
    }

    // Sent with a token that has since been replaced (a refresh finished while it was on its way): retry
    // with the current one rather than rotating again.
    const sentToken = config.headers.get('Authorization')
    const current = handlers.accessToken()
    if (current && sentToken !== `Bearer ${current}`) {
      return http.request(config)
    }

    refreshing ??= handlers.refresh().finally(() => {
      refreshing = null
    })
    if (!(await refreshing)) {
      handlers.sessionEnded()
      throw error
    }

    // Once only: a second 401 after a fresh token is a real refusal, not an expired token.
    config._retried = true
    return http.request(config)
  })

  installed = { request, response }
}

/** Removes what installAuth added (tests). */
export function uninstallAuth() {
  if (installed) {
    http.interceptors.request.eject(installed.request)
    http.interceptors.response.eject(installed.response)
    installed = null
  }
}
