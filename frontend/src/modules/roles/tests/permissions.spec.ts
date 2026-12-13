import { describe, expect, it } from 'vitest'

import {
  copyablePermissions,
  lockReason,
  organisationMenus,
  setPermissions,
  withinScope,
} from '../permissions'

import { catalogue } from './roleFixtures'

// The rules of the permission tree (specs/roles-and-permissions.md, 3.5).
const menus = organisationMenus(catalogue)
const fn = (code: string) => menus.flatMap((m) => m.functions).find((f) => f.code === code)!

describe('the permission tree', () => {
  it("leaves out the platform's permissions and a menu with nothing else", () => {
    expect(menus.map((m) => m.key)).toEqual(['vehicles', 'users', 'roles'])
    expect(menus[1]!.functions.map((f) => f.code)).toEqual(['user:read', 'user:write'])
  })

  it('ticks the view with a function, and unticks the functions with their view', () => {
    expect(setPermissions([], [fn('vehicle:write')], true, menus).sort()).toEqual([
      'vehicle:read',
      'vehicle:write',
    ])
    expect(
      setPermissions(
        ['vehicle:read', 'vehicle:write', 'role:read'],
        [fn('vehicle:read')],
        false,
        menus,
      ),
    ).toEqual(['role:read'])
    expect(
      setPermissions(['vehicle:read', 'vehicle:write'], [fn('vehicle:write')], false, menus),
    ).toEqual(['vehicle:read'])
  })

  it('locks what the Organisation Admin role keeps, and what no other role may have', () => {
    const locks = (admin: boolean, scope: 'all' | 'assigned' = 'all') =>
      menus
        .flatMap((m) => m.functions)
        .map((f) => [f.code, lockReason(f, admin, scope, menus)])
        .filter(([, reason]) => reason)
    expect(locks(true)).toEqual([
      ['user:read', 'kept'],
      ['user:write', 'kept'],
      ['role:read', 'kept'],
      ['role:write', 'kept'],
    ])
    expect(locks(false)).toEqual([
      ['user:write', 'adminOnly'],
      ['role:write', 'adminOnly'],
    ])
    expect(locks(false, 'assigned')[0]).toEqual(['vehicle:write', 'needsAllVehicles'])
  })

  it('drops what a role limited to assigned vehicles may not hold', () => {
    const codes = ['vehicle:read', 'vehicle:write', 'vehicle_record:write']
    expect(withinScope(codes, 'all', menus)).toEqual(codes)
    expect(withinScope(codes, 'assigned', menus)).toEqual(['vehicle:read', 'vehicle_record:write'])
  })

  it('copies a role without what only the Organisation Admin role may have', () => {
    expect(
      copyablePermissions(['user:read', 'user:write', 'role:write', 'vehicle:read'], menus),
    ).toEqual(['user:read', 'vehicle:read'])
  })
})
