import { http, HttpResponse } from 'msw'

import type { ApiSchema } from '@/shared/api/types'

type DemoAccount = ApiSchema<'DemoAccountResponse'>
type SignedInUser = ApiSchema<'SignedInUserResponse'>
type ProblemDetails = ApiSchema<'ProblemDetails'>
type ValidationProblemDetails = ApiSchema<'ValidationProblemDetails'>

/** Mock data only. The same shape and public demo password as the API's demo accounts (FR-A4). */
export const mockDemoPassword = 'FleetCheck-demo-2026'

export const mockDemoAccounts: DemoAccount[] = [
  ['orgadmin.a@demo.fleetcheck.test', 'Olivia Admin', 'Organisation Admin', 'Kauri Freight'],
  ['orguser.a@demo.fleetcheck.test', 'Oscar User', 'Organisation User', 'Kauri Freight'],
  ['orgadmin.b@demo.fleetcheck.test', 'Bella Admin', 'Organisation Admin', 'Harbour Rentals'],
  ['orguser.b@demo.fleetcheck.test', 'Ben User', 'Organisation User', 'Harbour Rentals'],
].map(([email, displayName, role, organisation]) => ({
  email: email as string,
  displayName: displayName as string,
  role: role as string,
  organisation: organisation as string,
  password: mockDemoPassword,
}))

// A copy of each role's permissions in SystemRoles.cs (SPEC 3.3), so mock mode shows the same menu as the
// API. Change both together.
const mockPermissions: Record<string, string[]> = {
  'Organisation Admin': [
    'dashboard:read',
    'todo:read',
    'todo:write',
    'vehicle:read',
    'vehicle:write',
    'vehicle_record:write',
    'vehicle:assign',
    'vehicle:return',
    'driver:read',
    'driver:write',
    'maintenance:read',
    'maintenance:write',
    'cost:read',
    'cost:write',
    'usage:read',
    'usage:write',
    'device:manage',
    'log:read',
    'class:read',
    'class:customise',
    'rule:read',
    'announcement:read',
    'report:generate',
    'user:read',
    'user:write',
    'role:read',
    'role:write',
    'tenant_setting:manage',
  ],
  'Organisation User': [
    'dashboard:read',
    'todo:read',
    'todo:write',
    'vehicle:read',
    'vehicle_record:write',
    'vehicle:return',
    'maintenance:read',
    'maintenance:write',
    'cost:read',
    'cost:write',
    'usage:read',
    'usage:write',
    'class:read',
    'rule:read',
    'announcement:read',
    'report:generate',
  ],
  'Super Admin': [
    'dashboard:read',
    'todo:read',
    'todo:write',
    'tenant:manage',
    'telematics_provider:manage',
    'platform_log:read',
    'class_default:manage',
    'rule:read',
    'rule:write',
    'announcement:read',
    'announcement:manage',
    'report:generate',
    'platform_user:manage',
    'role_template:manage',
    'system_setting:manage',
  ],
}

export function mockUser(account: DemoAccount): SignedInUser {
  return {
    id:
      '00000000-0000-7000-8000-' + String(mockDemoAccounts.indexOf(account) + 1).padStart(12, '0'),
    email: account.email,
    displayName: account.displayName,
    isPlatformUser: false, // Every shared account belongs to an organisation (FR-A4).
    roles: [
      {
        code: account.role.toLowerCase().replace('organisation', 'org').replace(' ', '_'),
        name: account.role,
      },
    ],
    permissions: mockPermissions[account.role] ?? [],
    organisationName: account.organisation,
    // Every mock account stands for a seeded demo account, as on the live demo.
    isDemo: true,
    // A shared account never gets the mark (FR-A4): it could never change its password.
    mustChangePassword: false,
    // As in the demo data, each Organisation User is linked to a driver (specs/demo-data.md).
    driver:
      account.role === 'Organisation User'
        ? { id: '00000000-0000-7000-8000-0000000000d1', name: account.displayName }
        : null,
    // As on the live site: mock mode keeps no files.
    filesEnabled: false,
    maxFileSizeMb: 1,
    timeZone: 'Pacific/Auckland',
    demoMode: true,
  }
}

/**
 * The mock-only Super Admin (SPEC 6.3): signs in with the public mock password, so the Super Admin's mock
 * screens can be reached. It is the one exception to FR-A4's "no fixed password for a platform user": it lives
 * only here, in the mock-mode handlers, which the live build never loads (main.ts imports them only when
 * VITE_USE_MOCK is true; tests/liveBundle.spec.ts checks the built files). It is not on the sign-in page.
 */
export const mockSuperAdmin: SignedInUser = {
  id: '00000000-0000-7000-8000-000000000099',
  email: 'superadmin@mock.fleetcheck.test',
  displayName: 'Mock Super Admin',
  isPlatformUser: true,
  roles: [{ code: 'super_admin', name: 'Super Admin' }],
  permissions: mockPermissions['Super Admin']!,
  organisationName: null,
  isDemo: false,
  mustChangePassword: false,
  driver: null,
  filesEnabled: false,
  maxFileSizeMb: null,
  timeZone: null,
  demoMode: true,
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

/** The signed-in user for an email: a shared account or the mock-only Super Admin. */
function userByEmail(email: string | undefined): SignedInUser | undefined {
  if (email === mockSuperAdmin.email) {
    return mockSuperAdmin
  }
  const account = mockDemoAccounts.find((a) => a.email === email)
  return account ? mockUser(account) : undefined
}

function accountFromHeader(request: Request) {
  return userByEmail(request.headers.get('Authorization')?.replace('Bearer mock-access-token:', ''))
}

export const authHandlers = [
  http.get('/api/auth/demo-accounts', () => HttpResponse.json(mockDemoAccounts)),

  http.post('/api/auth/login', async ({ request }) => {
    const body = (await request.json()) as ApiSchema<'LoginRequest'>
    const account = userByEmail(body.email.trim().toLowerCase())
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

  // FR-A3. The request checks come first, as in the API (ChangePasswordRequestValidator); then the password
  // cannot change: a shared account is refused with 403 (FR-A4), as on the live demo, and so is the mock-only
  // Super Admin, whose password is public and fixed (SPEC 6.3).
  http.post('/api/auth/change-password', async ({ request }) => {
    if (!accountFromHeader(request)) {
      return unauthorized()
    }
    const body = (await request.json()) as ApiSchema<'ChangePasswordRequest'>
    const errors: Record<string, string[]> = {}
    // As the API's NotEmpty, a value of only white space counts as not given.
    if (!body.currentPassword?.trim() || body.currentPassword.length > 256) {
      errors.currentPassword = ['The current password is required, at most 256 characters.']
    }
    if (!body.newPassword?.trim() || body.newPassword.length < 8 || body.newPassword.length > 256) {
      errors.newPassword = ['The new password must be 8 to 256 characters.']
    } else if (body.newPassword === body.currentPassword) {
      errors.newPassword = ['The new password must differ from the current one.']
    }
    if (Object.keys(errors).length > 0) {
      return HttpResponse.json<ValidationProblemDetails>(
        { status: 400, title: 'One or more validation errors occurred.', errors },
        { status: 400 },
      )
    }
    return HttpResponse.json<ProblemDetails>(
      { status: 403, title: 'Forbidden', detail: "A demo account's password cannot be changed." },
      { status: 403 },
    )
  }),

  http.get('/api/auth/me', ({ request }) => {
    const user = accountFromHeader(request)
    return user ? HttpResponse.json(user) : unauthorized()
  }),
]
