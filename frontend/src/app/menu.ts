import {
  Building2,
  ChartColumn,
  Gauge,
  IdCard,
  Layers,
  LayoutDashboard,
  ListChecks,
  Megaphone,
  RadioTower,
  Receipt,
  Scale,
  ScrollText,
  Settings,
  ShieldCheck,
  Truck,
  User,
  Users,
  Wrench,
} from 'lucide-vue-next'
import type { Component } from 'vue'

/**
 * The menu per role, SPEC 3.3. In the demo release it is defined here, not in the database (SPEC 3.2;
 * database-driven menus come in Release 3). Each entry lists the permissions that show it: any one of
 * them is enough, because one menu row can mean a different screen per role (Telematics is providers for
 * the Super Admin, the organisation's devices for the Org Admin). The codes are those the API grants in
 * SystemRoles.cs, so each role sees its column of the SPEC 3.3 table. The router builds its routes from
 * the same entries (routedEntries), so the guard checks what the menu shows. The sidebar groups and
 * icons, and the labels, follow docs/design-system.md section 5.
 */
export interface MenuEntry {
  /** Menu key and route name. */
  key: string
  /** vue-i18n key of the label, also the page title. */
  labelKey: string
  /** The route path. */
  path: string
  /** Shows the entry when the user has any of these; a list inside needs all of its own. Empty: every signed-in user. */
  permissions: PagePermissions
  /** Its sidebar group. */
  group: MenuGroupKey
  /** A lucide-vue-next icon, shown in the sidebar and on the Coming soon page. */
  icon: Component
  /** The page; without one the entry opens the Coming soon page (the feature is not built yet). */
  component?: () => Promise<Component>
  /** For a page not built yet: when it is planned (SPEC 13), shown on the Coming soon page. */
  planned?: Planned
}

/** Any one item is enough; an item that is a list needs all of its codes. */
export type PagePermissions = readonly (string | readonly string[])[]

export interface Planned {
  release: 'demo' | 'release2' | 'release3'
  iteration: string
}

export type MenuGroupKey = 'overview' | 'fleet' | 'compliance' | 'integrations' | 'administration'

/** The sidebar groups, in order. */
export const menuGroups: { key: MenuGroupKey; labelKey: string }[] = [
  { key: 'overview', labelKey: 'menu.groups.overview' },
  { key: 'fleet', labelKey: 'menu.groups.fleet' },
  { key: 'compliance', labelKey: 'menu.groups.compliance' },
  { key: 'integrations', labelKey: 'menu.groups.integrations' },
  { key: 'administration', labelKey: 'menu.groups.administration' },
]

const demo = (iteration: string): Planned => ({ release: 'demo', iteration })
const release2 = (iteration: string): Planned => ({ release: 'release2', iteration })
const release3 = (iteration: string): Planned => ({ release: 'release3', iteration })

/** The sidebar entries, grouped and in the order of docs/design-system.md section 5. */
export const menu: MenuEntry[] = [
  {
    key: 'dashboard',
    labelKey: 'menu.dashboard',
    path: '/',
    permissions: ['dashboard:read'],
    group: 'overview',
    icon: LayoutDashboard,
    // The organisation dashboard (specs/dashboard.md, Demo v1); a platform user still gets the system status page.
    component: () => import('@/modules/dashboard/pages/DashboardPage.vue'),
  },
  {
    key: 'todos',
    labelKey: 'menu.todos',
    path: '/todos',
    permissions: ['todo:read'],
    group: 'overview',
    icon: ListChecks,
    component: () => import('@/modules/todos/pages/TodosPage.vue'),
  },
  {
    key: 'announcements',
    labelKey: 'menu.announcements',
    path: '/announcements',
    permissions: ['announcement:read'],
    group: 'overview',
    icon: Megaphone,
    planned: release2('I9'),
  },
  {
    key: 'vehicles',
    labelKey: 'menu.vehicles',
    path: '/vehicles',
    permissions: ['vehicle:read'],
    group: 'fleet',
    icon: Truck,
    component: () => import('@/modules/vehicles/pages/VehiclesPage.vue'),
  },
  {
    key: 'drivers',
    labelKey: 'menu.drivers',
    path: '/drivers',
    permissions: ['driver:read'],
    group: 'fleet',
    icon: IdCard,
    // specs/vehicles.md, "Drivers and assignments" (FR-V4).
    component: () => import('@/modules/drivers/pages/DriversPage.vue'),
  },
  {
    key: 'maintenance',
    labelKey: 'menu.maintenance',
    path: '/maintenance',
    // The API also needs vehicle:read, since an entry is of a vehicle.
    permissions: [['maintenance:read', 'vehicle:read']],
    group: 'fleet',
    icon: Wrench,
    // The vehicle log (specs/maintenance-and-usage.md, task 2), as Costs below.
    component: () => import('@/modules/logEntries/pages/MaintenancePage.vue'),
  },
  {
    key: 'costs',
    labelKey: 'menu.costs',
    path: '/costs',
    permissions: [['cost:read', 'vehicle:read']],
    group: 'fleet',
    icon: Receipt,
    component: () => import('@/modules/logEntries/pages/CostsPage.vue'),
  },
  {
    key: 'usage',
    labelKey: 'menu.usage',
    path: '/usage',
    permissions: ['usage:read'],
    group: 'fleet',
    icon: Gauge,
    planned: release2('I7'),
  },
  // SPEC 13 places neither screen; Hugo's decision, I3, is recorded in docs/iterations.md (Noted for later iterations).
  {
    key: 'classes',
    labelKey: 'menu.classes',
    path: '/classes',
    permissions: ['class_default:manage', 'class:read'],
    group: 'compliance',
    icon: Layers,
    planned: demo('I3'),
  },
  {
    key: 'rules',
    labelKey: 'menu.rules',
    path: '/rules',
    permissions: ['rule:read'],
    group: 'compliance',
    icon: Scale,
    planned: demo('I3'),
  },
  {
    key: 'reports',
    labelKey: 'menu.reports',
    path: '/reports',
    permissions: ['report:generate'],
    group: 'compliance',
    icon: ChartColumn,
    planned: release3('I12'),
  },
  {
    key: 'telematics',
    labelKey: 'menu.telematics',
    path: '/telematics',
    permissions: ['telematics_provider:manage', 'device:manage'],
    group: 'integrations',
    icon: RadioTower,
    // No planned: SPEC 13's I5 builds the webhook and the live map, but names no devices or providers
    // screen, so the Coming soon page says only that it is not built yet.
  },
  {
    key: 'tenants',
    labelKey: 'menu.tenants',
    path: '/tenants',
    permissions: ['tenant:manage'],
    group: 'administration',
    icon: Building2,
    // SPEC 7.2, on sample data until the Organisation management API task (SPEC 6.3).
    component: () => import('@/modules/organisations/pages/OrganisationsPage.vue'),
  },
  {
    key: 'users',
    labelKey: 'menu.users',
    path: '/users',
    permissions: ['platform_user:manage', 'user:read'],
    group: 'administration',
    icon: Users,
    // specs/users.md: the Org Admin's users (task 2); the Super Admin's platform users are not built yet.
    component: () => import('@/modules/users/pages/UsersRoute.vue'),
  },
  {
    key: 'roles',
    labelKey: 'menu.roles',
    path: '/roles',
    permissions: ['role_template:manage', 'role:read'],
    group: 'administration',
    icon: ShieldCheck,
    // specs/roles-and-permissions.md, 3.5: an organisation's roles, or the Super Admin's role templates.
    component: () => import('@/modules/roles/pages/RolesRoute.vue'),
  },
  {
    key: 'logs',
    labelKey: 'menu.logs',
    path: '/logs',
    permissions: ['platform_log:read', 'log:read'],
    group: 'administration',
    icon: ScrollText,
    planned: release2('I9'),
  },
  {
    key: 'settings',
    labelKey: 'menu.settings',
    path: '/settings',
    permissions: ['system_setting:manage', 'tenant_setting:manage'],
    group: 'administration',
    icon: Settings,
    planned: release3('I11'),
  },
]

/** Profile is in the user menu, not the sidebar (design-system section 4.1); every signed-in user. */
export const profileEntry: Omit<MenuEntry, 'group'> = {
  key: 'profile',
  labelKey: 'menu.profile',
  path: '/profile',
  permissions: [],
  icon: User,
  component: () => import('@/modules/profile/pages/ProfilePage.vue'),
}

/**
 * A page under a menu entry, such as one organisation under Organisations. It has its parent's
 * permissions, so the guard checks what the menu shows; the sidebar marks the parent and the breadcrumb
 * names it.
 */
export interface SubPage {
  /** Route name. */
  key: string
  /** The menu entry it is under. */
  parent: string
  /** vue-i18n key of the page title. */
  labelKey: string
  path: string
  component: NonNullable<MenuEntry['component']>
}

export const subPages: SubPage[] = [
  {
    key: 'driver',
    parent: 'drivers',
    labelKey: 'drivers.detail.title',
    path: '/drivers/:driverId',
    component: () => import('@/modules/drivers/pages/DriverPage.vue'),
  },
  {
    key: 'role',
    parent: 'roles',
    labelKey: 'roles.editor.title',
    path: '/roles/:roleId',
    component: () => import('@/modules/roles/pages/RolePage.vue'),
  },
  {
    key: 'organisation',
    parent: 'tenants',
    labelKey: 'organisations.detail.title',
    path: '/tenants/:organisationId',
    component: () => import('@/modules/organisations/pages/OrganisationPage.vue'),
  },
  {
    key: 'vehicle',
    parent: 'vehicles',
    labelKey: 'vehicles.detail.title',
    path: '/vehicles/:vehicleId',
    component: () => import('@/modules/vehicles/pages/VehiclePage.vue'),
  },
]

/** Every page the router builds from the menu: the sidebar entries and the profile. */
export const routedEntries: Omit<MenuEntry, 'group'>[] = [...menu, profileEntry]

/** True when the user may open an entry with these permissions (any one item of them, or none needed). */
export function allows(permissions: PagePermissions, has: (code: string) => boolean) {
  return (
    permissions.length === 0 ||
    permissions.some((item) => (typeof item === 'string' ? has(item) : item.every(has)))
  )
}

/**
 * The groups this user sees, each with its visible entries; a group with none is left out. An entry whose page is not
 * built yet is left out too (Public Edition, feature-frozen): its route, its Coming soon page and its `planned` stay,
 * for when it is built.
 */
export function visibleMenu(has: (code: string) => boolean) {
  return menuGroups.flatMap((group) => {
    const entries = menu.filter(
      (e) => e.group === group.key && e.component !== undefined && allows(e.permissions, has),
    )
    return entries.length > 0 ? [{ ...group, entries }] : []
  })
}
