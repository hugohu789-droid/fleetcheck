import type { PermissionFunction, PermissionMenu, VehicleScope } from './types'

/**
 * The rules of the permission tree (specs/roles-and-permissions.md, 3.5), as pure functions, so the editor sends only
 * what the API accepts. The API checks them again.
 */

/** The menus an organisation's role can be given something on, each without the platform's own permissions. */
export function organisationMenus(menus: PermissionMenu[]): PermissionMenu[] {
  return menus
    .map((m) => ({ ...m, functions: m.functions.filter((f) => f.scope === 'organisation') }))
    .filter((m) => m.functions.length > 0)
}

const allFunctions = (menus: PermissionMenu[]) => menus.flatMap((m) => m.functions)

/** What the Organisation Admin role always keeps: managing users and roles, and the views those need. */
export function protectedCodes(menus: PermissionMenu[]): string[] {
  const adminOnly = allFunctions(menus).filter((f) => f.adminOnly)
  return [...new Set(adminOnly.flatMap((f) => (f.requires ? [f.requires, f.code] : [f.code])))]
}

/**
 * Why a checkbox cannot be changed: kept by the Organisation Admin role, not for any other role, or not for a role
 * limited to assigned vehicles.
 */
export function lockReason(
  fn: PermissionFunction,
  isAdminRole: boolean,
  scope: VehicleScope,
  menus: PermissionMenu[],
): 'kept' | 'adminOnly' | 'needsAllVehicles' | null {
  if (isAdminRole) return protectedCodes(menus).includes(fn.code) ? 'kept' : null
  if (fn.adminOnly) return 'adminOnly'
  return scope === 'assigned' && fn.needsAllVehicles ? 'needsAllVehicles' : null
}

/** `codes` without what a role of this scope may not hold. */
export function withinScope(
  codes: string[],
  scope: VehicleScope,
  menus: PermissionMenu[],
): string[] {
  if (scope === 'all') return codes
  const dropped = allFunctions(menus)
    .filter((f) => f.needsAllVehicles)
    .map((f) => f.code)
  return codes.filter((c) => !dropped.includes(c))
}

/**
 * `codes` with these functions ticked or unticked: ticking one also ticks the view it needs, and unticking a view
 * also unticks what needs it.
 */
export function setPermissions(
  codes: string[],
  changed: PermissionFunction[],
  on: boolean,
  menus: PermissionMenu[],
): string[] {
  const next = new Set(codes)
  for (const fn of changed) {
    if (on) {
      next.add(fn.code)
      if (fn.requires) next.add(fn.requires)
    } else {
      next.delete(fn.code)
      for (const other of allFunctions(menus))
        if (other.requires === fn.code) next.delete(other.code)
    }
  }
  return [...next]
}

/** What a copy of a role starts from: a copy is never an Organisation Admin role, so it leaves out what only that may hold. */
export function copyablePermissions(codes: string[], menus: PermissionMenu[]): string[] {
  const adminOnly = new Set(
    allFunctions(menus)
      .filter((f) => f.adminOnly)
      .map((f) => f.code),
  )
  return codes.filter((c) => !adminOnly.has(c))
}
