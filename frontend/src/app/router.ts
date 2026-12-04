import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'

import AdminLayout from '@/layouts/AdminLayout.vue'
import BlankLayout from '@/layouts/BlankLayout.vue'

import { menuLeaves } from './menu'

declare module 'vue-router' {
  interface RouteMeta {
    /** Open without signing in (login and the error pages). */
    public?: boolean
    /** Any one of these lets the user open the page (app/menu.ts). Empty or missing: any signed-in user. */
    permissions?: readonly string[]
    /** vue-i18n key of the page title. */
    titleKey?: string
  }
}

const comingSoon = () => import('./pages/ComingSoonPage.vue')

// A page without the menu (login, errors), open without signing in.
function blankPage(path: string, name: string, component: RouteRecordRaw['component']) {
  return {
    path,
    component: BlankLayout,
    children: [{ path: '', name, component: component!, meta: { public: true } }],
  } satisfies RouteRecordRaw
}

export const routes: RouteRecordRaw[] = [
  blankPage('/login', 'login', () => import('@/modules/auth/pages/LoginPage.vue')),
  blankPage('/403', 'forbidden', () => import('./pages/ForbiddenPage.vue')),
  {
    // The menu's pages (SPEC 3.3), one route per menu entry, checked by the guard (app/guard.ts).
    path: '/',
    component: AdminLayout,
    children: menuLeaves().map((entry) => ({
      path: entry.path!.slice(1),
      name: entry.key,
      component: entry.component ?? comingSoon,
      meta: { permissions: entry.permissions, titleKey: entry.labelKey },
    })),
  },
  blankPage('/:pathMatch(.*)*', 'notFound', () => import('./pages/NotFoundPage.vue')),
]

export function createAppRouter() {
  return createRouter({ history: createWebHistory(import.meta.env.BASE_URL), routes })
}
