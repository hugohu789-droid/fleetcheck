import { http } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'

export type AccessToken = ApiSchema<'AccessTokenResponse'>
export type SignedInUser = ApiSchema<'SignedInUserResponse'>
export type DemoAccount = ApiSchema<'DemoAccountResponse'>
export type LoginRequest = ApiSchema<'LoginRequest'>

// The calls a visitor makes first (the demo list, signing in, restoring a session) may wake the API and
// the database from zero, which can take up to 20 seconds on the live demo; the default 15 is too short.
const wakeUpTimeout = 30_000

/** POST /api/auth/login: an access token; the refresh token comes back as an HttpOnly cookie. */
export async function login(request: LoginRequest): Promise<AccessToken> {
  const { data } = await http.post<AccessToken>('/api/auth/login', request, {
    timeout: wakeUpTimeout,
  })
  return data
}

/** POST /api/auth/refresh: a new access token for the refresh-token cookie, which is rotated. */
export async function refresh(): Promise<AccessToken> {
  const { data } = await http.post<AccessToken>('/api/auth/refresh', undefined, {
    timeout: wakeUpTimeout,
  })
  return data
}

/** POST /api/auth/logout: revokes the refresh token. */
export async function logout(): Promise<void> {
  await http.post('/api/auth/logout')
}

/** GET /api/auth/me: the signed-in user, their roles and permissions. */
export async function getMe(): Promise<SignedInUser> {
  const { data } = await http.get<SignedInUser>('/api/auth/me')
  return data
}

/** GET /api/auth/demo-accounts: the five demo accounts (FR-A4); 404 when demo mode is off. */
export async function getDemoAccounts(): Promise<DemoAccount[]> {
  const { data } = await http.get<DemoAccount[]>('/api/auth/demo-accounts', {
    timeout: wakeUpTimeout,
  })
  return data
}
