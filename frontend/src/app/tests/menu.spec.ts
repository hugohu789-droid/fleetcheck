import { describe, expect, it } from 'vitest'

import { menu, menuGroups, profileEntry, routedEntries, visibleMenu } from '@/app/menu'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'

// The mock users carry each role's permissions as SystemRoles.cs grants them (mocks/auth.ts).
function groupsFor(role: string) {
  const account = mockDemoAccounts.find((a) => a.role === role)!
  const permissions = new Set(mockUser(account).permissions)
  return visibleMenu((code) => permissions.has(code)).map((g) => [
    g.key,
    g.entries.map((e) => e.key),
  ])
}

// SPEC 3.3, one column per role, grouped as docs/design-system.md section 5 lays the sidebar out.
describe('menu per role (SPEC 3.3, design-system section 5)', () => {
  it('Super Admin: Overview, Compliance, Integrations and Administration', () => {
    expect(groupsFor('Super Admin')).toEqual([
      ['overview', ['dashboard', 'todos', 'announcements']],
      ['compliance', ['classes', 'rules', 'reports']],
      ['integrations', ['telematics']],
      ['administration', ['tenants', 'users', 'logs', 'settings']],
    ])
  })

  it('Organisation Admin: all five groups, without Organisations', () => {
    expect(groupsFor('Organisation Admin')).toEqual([
      ['overview', ['dashboard', 'todos', 'announcements']],
      ['fleet', ['vehicles', 'drivers', 'maintenance', 'costs', 'usage']],
      ['compliance', ['classes', 'rules', 'reports']],
      ['integrations', ['telematics']],
      ['administration', ['users', 'logs', 'settings']],
    ])
  })

  it('Organisation User: Overview, Fleet and Compliance', () => {
    expect(groupsFor('Organisation User')).toEqual([
      ['overview', ['dashboard', 'todos', 'announcements']],
      ['fleet', ['vehicles', 'drivers', 'maintenance', 'costs', 'usage']],
      ['compliance', ['classes', 'rules', 'reports']],
    ])
  })

  it('leaves out a group with no visible entry', () => {
    expect(visibleMenu(() => false)).toEqual([])
  })

  it('gives every entry an icon, and every group a label', () => {
    for (const group of menuGroups) {
      expect(group.labelKey).toMatch(/^menu\.groups\./)
    }
    expect(menu.filter((entry) => !entry.icon).map((entry) => entry.key)).toEqual([])
  })

  it('gives a page not built yet the release SPEC 13 or a recorded decision plans it for, and no guess', () => {
    const planned = Object.fromEntries(
      routedEntries.filter((e) => !e.component).map((e) => [e.key, e.planned]),
    )
    expect(planned).toEqual({
      todos: { release: 'demo', iteration: 'I4' },
      announcements: { release: 'release2', iteration: 'I9' },
      vehicles: { release: 'demo', iteration: 'I2' },
      drivers: { release: 'demo', iteration: 'I2' },
      maintenance: { release: 'release2', iteration: 'I7' },
      costs: { release: 'release2', iteration: 'I7' },
      usage: { release: 'release2', iteration: 'I7' },
      // Not placed in SPEC 13; Hugo: with the compliance engine, I3.
      classes: { release: 'demo', iteration: 'I3' },
      rules: { release: 'demo', iteration: 'I3' },
      reports: { release: 'release3', iteration: 'I12' },
      // No screen named in SPEC 13 or docs/iterations.md.
      telematics: undefined,
      tenants: { release: 'demo', iteration: 'I2' },
      users: undefined,
      logs: { release: 'release2', iteration: 'I9' },
      settings: { release: 'release3', iteration: 'I11' },
      profile: { release: 'demo', iteration: 'I1' },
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

  it('keeps Profile out of the sidebar: it is in the user menu, for every signed-in user', () => {
    expect(menu.map((e) => e.key)).not.toContain('profile')
    expect(profileEntry).toMatchObject({ key: 'profile', path: '/profile', permissions: [] })
  })
})
