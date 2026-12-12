import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios'

import { problemCode } from './errors'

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
  /**
   * Called when the API refuses a request because the account must change its temporary password first (FR-A1),
   * for example after an Org Admin reset it while the user was signed in.
   */
  passwordChangeRequired?(): void
}

// Auth calls that must not trigger a refresh: a 401 there means wrong credentials or no session,
// and refreshing after a refused refresh would loop.
const noRefreshPaths = ['/api/auth/login', '/api/auth/refresh']

interface RetriedConfig extends InternalAxiosRequestConfig {
  _retried?: boolean
}

let installed: { request: number; response: number } | null = null

// The refresh running now, whoever started it (a 401 here, or the session restore at page load).
let refreshing: Promise<boolean> | null = null
// The refused refresh the session end was last reported for.
let endedFor: Promise<boolean> | null = null

/** The refresh running now, if any (the auth store's sign-in waits for it). */
export function runningRefresh(): Promise<boolean> | null {
  return refreshing
}

/**
 * Runs `refresh`, or joins the one already running. Everything that refreshes goes through here, so the
 * refresh token is rotated once at a time: the API treats a second use of a rotated token as theft and
 * ends the session.
 */
export function refreshOnce(refresh: () => Promise<boolean>): Promise<boolean> {
  refreshing ??= refresh().finally(() => {
    refreshing = null
  })
  return refreshing
}

/**
 * Adds the access token to every request and, on a 401, refreshes once and retries (SPEC 6.3). Requests
 * that fail, or start, while a refresh is running wait for that same refresh (refreshOnce).
 */
export function installAuth(handlers: AuthHandlers) {
  uninstallAuth()

  const request = http.interceptors.request.use(async (config: RetriedConfig) => {
    // SPEC 6.3: a request started while a refresh runs waits for it, so it goes out with the new token
    // instead of failing with the old one and asking for another refresh. If the refresh is refused there
    // is no session (the request that started it reports that): this one goes out without a token, as
    // anonymous endpoints such as the demo list must still work, and a 401 does not refresh again. If the
    // refresh failed (network, 5xx), the session may still be there, so a 401 may refresh as usual.
    if (refreshing && !noRefreshPaths.includes(config.url ?? '')) {
      if ((await refreshing.catch(() => null)) === false) {
        config._retried = true
      }
    }
    const token = handlers.accessToken()
    if (token) {
      config.headers.set('Authorization', `Bearer ${token}`)
    }
    return config
  })

  const response = http.interceptors.response.use(undefined, async (error: unknown) => {
    if (
      error instanceof AxiosError &&
      error.response?.status === 403 &&
      problemCode(error) === 'password-change-required'
    ) {
      handlers.passwordChangeRequired?.()
      throw error
    }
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

    const attempt = refreshOnce(handlers.refresh)
    if (!(await attempt)) {
      // Reported once per refused refresh, however many requests were waiting on it.
      if (endedFor !== attempt) {
        endedFor = attempt
        handlers.sessionEnded()
      }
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
  refreshing = null
  endedFor = null
}
