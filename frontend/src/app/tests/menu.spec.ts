import * as lucide from 'lucide-vue-next'
import { describe, expect, it } from 'vitest'

import { createAppI18n } from '@/app/i18n'
import { menu, menuGroups, profileEntry, routedEntries, subPages, visibleMenu } from '@/app/menu'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockSuperAdmin, mockUser } from '@/mocks/auth'

// The mock users carry each role's permissions as SystemRoles.cs grants them (mocks/auth.ts). The Super Admin
// is the mock-only one (SPEC 6.3), not a shared account (FR-A4).
function groupsFor(role: string) {
  const account = mockDemoAccounts.find((a) => a.role === role)
  const permissions = new Set((account ? mockUser(account) : mockSuperAdmin).permissions)
  return visibleMenu((code) => permissions.has(code)).map((g) => [
    g.key,
    g.entries.map((e) => e.key),
  ])
}

// SPEC 3.3, one column per role, grouped as docs/design-system.md section 5 lays the sidebar out. Only pages that are
// built: the Public Edition leaves the others out of the menu.
describe('menu per role (SPEC 3.3, design-system section 5)', () => {
  it('Super Admin: Overview and Administration', () => {
    expect(groupsFor('Super Admin')).toEqual([
      ['overview', ['dashboard', 'todos']],
      ['administration', ['tenants', 'users', 'roles']],
    ])
  })

  it('Organisation Admin: Overview, Fleet and Administration, without Organisations', () => {
    expect(groupsFor('Organisation Admin')).toEqual([
      ['overview', ['dashboard', 'todos']],
      ['fleet', ['vehicles', 'drivers', 'maintenance', 'costs']],
      ['administration', ['users', 'roles']],
    ])
  })

  it('Organisation User: Overview and Fleet', () => {
    expect(groupsFor('Organisation User')).toEqual([
      ['overview', ['dashboard', 'todos']],
      ['fleet', ['vehicles', 'maintenance', 'costs']],
    ])
  })

  it('leaves out exactly the pages not built yet, which keep their routes', () => {
    const shown = new Set(visibleMenu(() => true).flatMap((g) => g.entries.map((e) => e.key)))
    const hidden = menu.filter((e) => !shown.has(e.key)).map((e) => e.key)
    expect(hidden).toEqual(menu.filter((e) => !e.component).map((e) => e.key))
    expect(hidden).toEqual([
      'announcements',
      'usage',
      'classes',
      'rules',
      'reports',
      'telematics',
      'logs',
      'settings',
    ])
    const router = createAppRouter()
    for (const key of hidden) {
      expect(router.resolve({ name: key }).meta.planned).toEqual(
        menu.find((e) => e.key === key)!.planned,
      )
    }
  })

  it('leaves out a group with no visible entry', () => {
    expect(visibleMenu(() => false)).toEqual([])
  })

  it('shows each entry in its group, with its label, route and icon (design-system section 5 table)', () => {
    // Copied from docs/design-system.md section 5 by hand; the labels as the user reads them.
    const table = [
      ['Overview', 'Dashboard', '/', 'LayoutDashboard'],
      ['Overview', 'To-dos', '/todos', 'ListChecks'],
      ['Overview', 'Announcements', '/announcements', 'Megaphone'],
      ['Fleet', 'Vehicles', '/vehicles', 'Truck'],
      ['Fleet', 'Drivers', '/drivers', 'IdCard'],
      ['Fleet', 'Maintenance', '/maintenance', 'Wrench'],
      ['Fleet', 'Costs', '/costs', 'Receipt'],
      ['Fleet', 'Usage', '/usage', 'Gauge'],
      ['Compliance', 'Vehicle classes', '/classes', 'Layers'],
      ['Compliance', 'Compliance rules', '/rules', 'Scale'],
      ['Compliance', 'Reports', '/reports', 'ChartColumn'],
      ['Integrations', 'Telematics', '/telematics', 'RadioTower'],
      ['Administration', 'Organisations', '/tenants', 'Building2'],
      ['Administration', 'Users', '/users', 'Users'],
      ['Administration', 'Roles', '/roles', 'ShieldCheck'],
      ['Administration', 'System logs', '/logs', 'ScrollText'],
      ['Administration', 'Settings', '/settings', 'Settings'],
    ]
    const { t } = createAppI18n().global
    const groupLabel = (key: string) => t(menuGroups.find((g) => g.key === key)!.labelKey)
    // lucide exports one icon under several names (ChartColumn is also BarChart3), so the table's
    // name is looked up and the components compared by identity.
    const icons = lucide as unknown as Record<string, unknown>
    const rows = menu.map((e, i) => {
      const name = table[i]?.[3] ?? ''
      return [groupLabel(e.group), t(e.labelKey), e.path, icons[name] === e.icon ? name : '(other)']
    })
    expect(rows).toEqual(table)
  })

  it('gives a page not built yet the release SPEC 13 or a recorded decision plans it for, and no guess', () => {
    const planned = Object.fromEntries(
      routedEntries.filter((e) => !e.component).map((e) => [e.key, e.planned]),
    )
    expect(planned).toEqual({
      announcements: { release: 'release2', iteration: 'I9' },
      usage: { release: 'release2', iteration: 'I7' },
      // Not placed in SPEC 13; Hugo: with the compliance engine, I3.
      classes: { release: 'demo', iteration: 'I3' },
      rules: { release: 'demo', iteration: 'I3' },
      reports: { release: 'release3', iteration: 'I12' },
      // No screen named in SPEC 13 or docs/iterations.md.
      telematics: undefined,
      users: undefined,
      logs: { release: 'release2', iteration: 'I9' },
      settings: { release: 'release3', iteration: 'I11' },
    })
  })

  it('every entry and the profile have a route with their permissions, so the guard checks what the menu shows', () => {
    const router = createAppRouter()
    expect(routedEntries).toEqual([...menu, profileEntry])
    for (const entry of routedEntries) {
      const route = router.resolve({ name: entry.key })
      expect(route.path).toBe(entry.path)
      expect(route.meta.permissions).toEqual(entry.permissions)
      expect(route.meta.titleKey).toBe(entry.labelKey)
    }
    expect(new Set(routedEntries.map((e) => e.key)).size).toBe(routedEntries.length)
  })

  it('gives a page under an entry the permissions of its parent, so the guard checks what the menu shows', () => {
    const router = createAppRouter()
    expect(subPages.length).toBeGreaterThan(0)
    for (const page of subPages) {
      const parent = menu.find((e) => e.key === page.parent)!
      // Each parameter the path names, such as :organisationId or :vehicleId.
      const params = Object.fromEntries([...page.path.matchAll(/:(\w+)/g)].map((m) => [m[1], 'x']))
      const route = router.resolve({ name: page.key, params })
      expect(route.meta.permissions).toEqual(parent.permissions)
      expect(route.meta.menuKey).toBe(parent.key)
      expect(route.meta.titleKey).toBe(page.labelKey)
      // Under its parent's address, and not a key the menu already uses.
      expect(page.path.startsWith(`${parent.path}/`)).toBe(true)
      expect(routedEntries.some((e) => e.key === page.key)).toBe(false)
    }
  })

  it('keeps Profile out of the sidebar: it is in the user menu, for every signed-in user', () => {
    expect(menu.map((e) => e.key)).not.toContain('profile')
    expect(profileEntry).toMatchObject({ key: 'profile', path: '/profile', permissions: [] })
  })
})
