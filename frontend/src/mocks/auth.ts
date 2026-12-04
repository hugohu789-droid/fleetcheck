import { http, HttpResponse } from 'msw'

import type { ApiSchema } from '@/shared/api/types'

type DemoAccount = ApiSchema<'DemoAccountResponse'>
type SignedInUser = ApiSchema<'SignedInUserResponse'>
type ProblemDetails = ApiSchema<'ProblemDetails'>

/** Mock data only. The same shape and public demo password as the API's demo accounts (FR-A4). */
export const mockDemoPassword = 'FleetCheck-demo-2026'

export const mockDemoAccounts: DemoAccount[] = [
  ['orgadmin.a@demo.fleetcheck.test', 'Olivia Admin', 'Organisation Admin', 'Kauri Freight'],
  ['orguser.a@demo.fleetcheck.test', 'Oscar User', 'Organisation User', 'Kauri Freight'],
  ['orgadmin.b@demo.fleetcheck.test', 'Bella Admin', 'Organisation Admin', 'Harbour Rentals'],
  ['orguser.b@demo.fleetcheck.test', 'Ben User', 'Organisation User', 'Harbour Rentals'],
  ['superadmin@demo.fleetcheck.test', 'Sam Super Admin', 'Super Admin', null],
].map(([email, displayName, role, organisation]) => ({
  email: email as string,
  displayName: displayName as string,
  role: role as string,
  organisation,
  password: mockDemoPassword,
}))

// A few permissions per role, enough for the menu in mock mode; the API's list is in SystemRoles.cs.
const mockPermissions: Record<string, string[]> = {
  'Organisation Admin': [
    'dashboard:read',
    'vehicle:read',
    'vehicle:write',
    'user:read',
    'user:write',
  ],
  'Organisation User': ['dashboard:read', 'vehicle:read'],
  'Super Admin': ['dashboard:read', 'tenant:manage', 'system_setting:manage'],
}

export function mockUser(account: DemoAccount): SignedInUser {
  return {
    id:
      '00000000-0000-7000-8000-' + String(mockDemoAccounts.indexOf(account) + 1).padStart(12, '0'),
    email: account.email,
    displayName: account.displayName,
    isPlatformUser: account.organisation === null,
    roles: [account.role.toLowerCase().replace('organisation', 'org').replace(' ', '_')],
    permissions: mockPermissions[account.role] ?? [],
  }
}

// The mock "refresh-token cookie": who is signed in. It lives in the page's memory, so in mock mode a
// reload signs out; against the API the HttpOnly cookie keeps the session (auth store, restoreSession).
let signedInEmail: string | null = null

/** Resets the mock session (tests). */
export function resetMockSession() {
  signedInEmail = null
}

const unauthorized = () =>
  HttpResponse.json<ProblemDetails>({ status: 401, title: 'Unauthorized' }, { status: 401 })

function token(email: string): ApiSchema<'AccessTokenResponse'> {
  return {
    accessToken: `mock-access-token:${email}`,
    tokenType: 'Bearer',
    expiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
  }
}

function accountFromHeader(request: Request) {
  const email = request.headers.get('Authorization')?.replace('Bearer mock-access-token:', '')
  return mockDemoAccounts.find((a) => a.email === email)
}

export const authHandlers = [
  http.get('/api/auth/demo-accounts', () => HttpResponse.json(mockDemoAccounts)),

  http.post('/api/auth/login', async ({ request }) => {
    const body = (await request.json()) as ApiSchema<'LoginRequest'>
    const account = mockDemoAccounts.find((a) => a.email === body.email.trim().toLowerCase())
    if (!account || body.password !== mockDemoPassword) {
      return HttpResponse.json<ProblemDetails>(
        { status: 401, title: 'Unauthorized', detail: 'The email or password is not correct.' },
        { status: 401 },
      )
    }
    signedInEmail = account.email
    return HttpResponse.json(token(account.email))
  }),

  http.post('/api/auth/refresh', () =>
    signedInEmail ? HttpResponse.json(token(signedInEmail)) : unauthorized(),
  ),

  http.post('/api/auth/logout', ({ request }) => {
    if (!accountFromHeader(request)) {
      return unauthorized()
    }
    signedInEmail = null
    return new HttpResponse(null, { status: 204 })
  }),

  http.get('/api/auth/me', ({ request }) => {
    const account = accountFromHeader(request)
    return account ? HttpResponse.json(mockUser(account)) : unauthorized()
  }),
]
