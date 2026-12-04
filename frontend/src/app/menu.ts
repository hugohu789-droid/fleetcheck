import type { Component } from 'vue'

/**
 * The menu per role, SPEC 3.3. In the demo release it is defined here, not in the database (SPEC 3.2;
 * database-driven menus come in Release 3). Each entry lists the permissions that show it: any one of
 * them is enough, because one menu row can mean a different screen per role (Telematics devices is
 * providers for the Super Admin, the organisation's devices for the Org Admin). The codes are those the
 * API grants in SystemRoles.cs, so each role sees its column of the SPEC 3.3 table. The router builds its
 * routes from the same entries (menuRoutes), so the guard checks what the menu shows.
 */
export interface MenuEntry {
  /** Menu key and route name. */
  key: string
  /** vue-i18n key of the label, also the page title. */
  labelKey: string
  /** The route path, for a leaf. */
  path?: string
  /** Shows the entry when the user has any of these. Empty: every signed-in user. */
  permissions: readonly string[]
  /** The page; without one the entry opens the Coming soon page (the feature is not built yet). */
  component?: () => Promise<Component>
  /** Sub-entries; a group shows when any of them shows. */
  children?: MenuEntry[]
}

export const menu: MenuEntry[] = [
  {
    key: 'dashboard',
    labelKey: 'menu.dashboard',
    path: '/',
    permissions: ['dashboard:read'],
    // The dashboards (FR-D) are not built yet; until then this is the home page with the system status.
    component: () => import('@/modules/home/pages/HomePage.vue'),
  },
  { key: 'todos', labelKey: 'menu.todos', path: '/todos', permissions: ['todo:read'] },
  {
    key: 'tenants',
    labelKey: 'menu.tenants',
    path: '/tenants',
    permissions: ['tenant:manage'],
  },
  { key: 'vehicles', labelKey: 'menu.vehicles', path: '/vehicles', permissions: ['vehicle:read'] },
  { key: 'drivers', labelKey: 'menu.drivers', path: '/drivers', permissions: ['driver:read'] },
  {
    key: 'records',
    labelKey: 'menu.records',
    permissions: [],
    children: [
      {
        key: 'maintenance',
        labelKey: 'menu.maintenance',
        path: '/maintenance',
        permissions: ['maintenance:read'],
      },
      { key: 'costs', labelKey: 'menu.costs', path: '/costs', permissions: ['cost:read'] },
      { key: 'usage', labelKey: 'menu.usage', path: '/usage', permissions: ['usage:read'] },
    ],
  },
  {
    key: 'telematics',
    labelKey: 'menu.telematics',
    path: '/telematics',
    permissions: ['telematics_provider:manage', 'device:manage'],
  },
  {
    key: 'logs',
    labelKey: 'menu.logs',
    path: '/logs',
    permissions: ['platform_log:read', 'log:read'],
  },
  {
    key: 'classes',
    labelKey: 'menu.classes',
    path: '/classes',
    permissions: ['class_default:manage', 'class:read'],
  },
  { key: 'rules', labelKey: 'menu.rules', path: '/rules', permissions: ['rule:read'] },
  {
    key: 'announcements',
    labelKey: 'menu.announcements',
    path: '/announcements',
    permissions: ['announcement:read'],
  },
  { key: 'reports', labelKey: 'menu.reports', path: '/reports', permissions: ['report:generate'] },
  {
    key: 'users',
    labelKey: 'menu.users',
    path: '/users',
    permissions: ['platform_user:manage', 'user:read'],
  },
  {
    key: 'settings',
    labelKey: 'menu.settings',
    path: '/settings',
    permissions: ['system_setting:manage', 'tenant_setting:manage'],
  },
  { key: 'profile', labelKey: 'menu.profile', path: '/profile', permissions: [] },
]

/** True when the user may open an entry with these permissions (any one of them, or none needed). */
export function allows(permissions: readonly string[], has: (code: string) => boolean) {
  return permissions.length === 0 || permissions.some((code) => has(code))
}

/** The entries this user sees; a group without a visible child is left out. */
export function visibleMenu(has: (code: string) => boolean, entries = menu): MenuEntry[] {
  return entries.flatMap((entry) => {
    if (entry.children) {
      const children = visibleMenu(has, entry.children)
      return children.length > 0 ? [{ ...entry, children }] : []
    }
    return allows(entry.permissions, has) ? [entry] : []
  })
}

/** Every leaf, for the router. */
export function menuLeaves(entries = menu): MenuEntry[] {
  return entries.flatMap((entry) => (entry.children ? menuLeaves(entry.children) : [entry]))
}
