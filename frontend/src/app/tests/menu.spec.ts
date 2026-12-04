import { describe, expect, it } from 'vitest'

import { menu, menuLeaves, visibleMenu, type MenuEntry } from '@/app/menu'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'

// The mock users carry each role's permissions as SystemRoles.cs grants them (mocks/auth.ts).
function keysFor(role: string) {
  const account = mockDemoAccounts.find((a) => a.role === role)!
  const permissions = new Set(mockUser(account).permissions)
  const keys = (entries: MenuEntry[]): string[] =>
    entries.flatMap((e) => (e.children ? [e.key, ...keys(e.children)] : [e.key]))
  return keys(visibleMenu((code) => permissions.has(code)))
}

// SPEC 3.3, one column per role: the rows marked "No" are the ones missing.
describe('menu per role (SPEC 3.3)', () => {
  it('Super Admin: platform rows, no vehicles, drivers or maintenance, costs and usage', () => {
    expect(keysFor('Super Admin')).toEqual([
      'dashboard',
      'todos',
      'tenants',
      'telematics',
      'logs',
      'classes',
      'rules',
      'announcements',
      'reports',
      'users',
      'settings',
      'profile',
    ])
  })

  it('Organisation Admin: every row except organisations and subscriptions', () => {
    expect(keysFor('Organisation Admin')).toEqual([
      'dashboard',
      'todos',
      'vehicles',
      'drivers',
      'records',
      'maintenance',
      'costs',
      'usage',
      'telematics',
      'logs',
      'classes',
      'rules',
      'announcements',
      'reports',
      'users',
      'settings',
      'profile',
    ])
  })

  it('Organisation User: no organisations, telematics, logs, users or settings', () => {
    expect(keysFor('Organisation User')).toEqual([
      'dashboard',
      'todos',
      'vehicles',
      'drivers',
      'records',
      'maintenance',
      'costs',
      'usage',
      'classes',
      'rules',
      'announcements',
      'reports',
      'profile',
    ])
  })

  it('a user with no permissions sees only the profile', () => {
    expect(visibleMenu(() => false).map((e) => e.key)).toEqual(['profile'])
  })

  it('every entry has a route with its permissions, so the guard checks what the menu shows', () => {
    const router = createAppRouter()
    for (const entry of menuLeaves()) {
      const route = router.resolve({ name: entry.key })
      expect(route.path).toBe(entry.path)
      expect(route.meta.permissions).toEqual(entry.permissions)
    }
    expect(new Set(menuLeaves().map((e) => e.key)).size).toBe(menuLeaves().length)
    expect(menu.length).toBeGreaterThan(0)
  })
})
