import type { PermissionFunction, PermissionMenu, Role, RoleTemplate } from '../types'

// Roles and a small catalogue shaped as the real API's answers, for this module's tests.

export const roleId = (n: number) =>
  `00000000-0000-7000-8000-0000000002${String(n).padStart(2, '0')}`

const fn = (
  code: string,
  name: string,
  requires: string | null = null,
  rest: Partial<PermissionFunction> = {},
): PermissionFunction => ({
  code,
  name,
  requires,
  scope: 'organisation',
  adminOnly: false,
  needsAllVehicles: false,
  ...rest,
})

export const catalogue: PermissionMenu[] = [
  {
    key: 'vehicles',
    functions: [
      fn('vehicle:read', 'See vehicles'),
      fn('vehicle:write', 'Edit vehicles', 'vehicle:read', { needsAllVehicles: true }),
      fn('vehicle_record:write', 'Add records', 'vehicle:read'),
    ],
  },
  {
    key: 'users',
    functions: [
      fn('user:read', 'See users'),
      fn('user:write', 'Edit users', 'user:read', { adminOnly: true }),
      fn('platform_user:manage', 'Manage platform users', null, { scope: 'platform' }),
    ],
  },
  {
    key: 'roles',
    functions: [
      fn('role:read', 'See roles'),
      fn('role:write', 'Edit roles', 'role:read', { adminOnly: true }),
    ],
  },
  {
    key: 'tenants',
    functions: [fn('tenant:manage', 'Manage organisations', null, { scope: 'platform' })],
  },
]

export const role = (overrides: Partial<Role> = {}): Role => ({
  id: roleId(3),
  code: 'custom_yard',
  name: 'Yard staff',
  templateCode: null,
  vehicleScope: 'all',
  status: 'active',
  isProtected: false,
  isLocked: false,
  activeUserCount: 0,
  permissions: ['vehicle:read', 'vehicle:write'],
  rowVersion: 5,
  ...overrides,
})

export const seedRoles = (): Role[] => [
  role({
    id: roleId(1),
    code: 'org_admin',
    name: 'Organisation Admin',
    templateCode: 'org_admin',
    isProtected: true,
    activeUserCount: 2,
    permissions: ['role:read', 'role:write', 'user:read', 'user:write', 'vehicle:read'],
  }),
  role({
    id: roleId(2),
    code: 'org_user',
    name: 'Organisation User',
    templateCode: 'org_user',
    activeUserCount: 1,
    permissions: ['vehicle:read'],
  }),
  role(),
]

export const template = (overrides: Partial<RoleTemplate> = {}): RoleTemplate => ({
  id: roleId(9),
  code: 'fleet_manager',
  name: 'Fleet Manager',
  vehicleScope: 'all',
  isProtected: false,
  permissions: ['vehicle:read'],
  rowVersion: 7,
  ...overrides,
})
