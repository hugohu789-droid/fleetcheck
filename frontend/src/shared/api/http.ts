import axios from 'axios'

/**
 * The HTTP client for the FleetCheck API. Every API call goes through it. By default it calls the
 * app's own origin, where Nginx (production) or the Vite dev server forwards /api to the back end,
 * so there is no CORS and the refresh-token cookie can stay SameSite=Strict (SPEC 11.1).
 */
export const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? '',
  timeout: 15_000,
})
