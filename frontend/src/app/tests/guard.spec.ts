import { describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'

import { installRouteGuard, type RouteAccess } from '@/app/guard'
import { routes } from '@/app/router'

function setup(access: Partial<RouteAccess> & { permissions?: string[] } = {}) {
  const router = createRouter({ history: createMemoryHistory(), routes })
  const permissions = new Set(access.permissions ?? [])
  installRouteGuard(router, {
    restored: access.restored ?? (() => Promise.resolve()),
    isSignedIn: access.isSignedIn ?? (() => false),
    hasPermission: access.hasPermission ?? ((code) => permissions.has(code)),
    mustChangePassword: access.mustChangePassword ?? (() => false),
  })
  return router
}

describe('route guard (SPEC 6.3)', () => {
  it('keeps a user who must change the temporary password on the profile page (FR-A1)', async () => {
    const router = setup({
      isSignedIn: () => true,
      permissions: ['vehicle:read'],
      mustChangePassword: () => true,
    })

    await router.push('/vehicles')
    expect(router.currentRoute.value.name).toBe('profile')

    await router.push('/profile')
    expect(router.currentRoute.value.name).toBe('profile')
  })

  it('sends a visitor who is not signed in to the login page, with the page to come back to', async () => {
    const router = setup()

    await router.push('/vehicles?page=2')

    expect(router.currentRoute.value.name).toBe('login')
    expect(router.currentRoute.value.query.redirect).toBe('/vehicles?page=2')
  })

  it('shows a visitor opening the site root the public page', async () => {
    const router = setup()

    await router.push('/')

    expect(router.currentRoute.value.name).toBe('welcome')
  })

  it('sends a session that has ended to the login page, also on the way to the site root', async () => {
    let signedIn = true
    const router = setup({ isSignedIn: () => signedIn, permissions: ['dashboard:read'] })
    await router.push('/profile')
    signedIn = false

    await router.push('/')

    expect(router.currentRoute.value.name).toBe('login')
    expect(router.currentRoute.value.query.redirect).toBeUndefined()
  })

  it('does not keep a visitor at the site root waiting while the API wakes, but does for a page', async () => {
    const router = setup({ restored: () => new Promise(() => {}) })

    await router.push('/')
    expect(router.currentRoute.value.name).toBe('welcome')

    const page = router.push('/vehicles').then(() => 'opened')
    const later = new Promise((resolve) => setTimeout(() => resolve('waiting'), 2_000))
    expect(await Promise.race([page, later])).toBe('waiting')
  })

  it('sends a signed-in user without the permission to /403', async () => {
    const router = setup({ isSignedIn: () => true, permissions: ['vehicle:read'] })

    await router.push('/tenants')

    expect(router.currentRoute.value.name).toBe('forbidden')
    expect(router.currentRoute.value.path).toBe('/403')
  })

  it.each([
    [['vehicle:read'], 'vehicles'],
    // Usage is not built, so not in the menu: the first entry shown is Roles.
    [['role:read', 'usage:read'], 'roles'],
    // Costs and Maintenance need vehicle:read too, so these roles do not land on a page the API refuses.
    [['role:read', 'cost:read'], 'roles'],
    [['role:read', 'maintenance:read'], 'roles'],
    [[], 'profile'],
  ])(
    'starts a role without the dashboard (%j) on its first menu entry',
    async (permissions, name) => {
      const router = setup({ isSignedIn: () => true, permissions })

      for (const path of ['/', '/login']) {
        await router.push('/403')
        await router.push(path)
        expect(router.currentRoute.value.name).toBe(name)
      }
    },
  )

  it('checks a page under an entry with the permissions of the entry (one organisation needs tenant:manage)', async () => {
    const orgAdmin = setup({ isSignedIn: () => true, permissions: ['vehicle:read', 'user:read'] })
    await orgAdmin.push('/tenants/00000000-0000-7000-9000-000000000001')
    expect(orgAdmin.currentRoute.value.name).toBe('forbidden')

    const superAdmin = setup({ isSignedIn: () => true, permissions: ['tenant:manage'] })
    await superAdmin.push('/tenants/00000000-0000-7000-9000-000000000001')
    expect(superAdmin.currentRoute.value.name).toBe('organisation')
  })

  it('opens a page when the user has any one of its permissions', async () => {
    const router = setup({ isSignedIn: () => true, permissions: ['device:manage'] })

    await router.push('/telematics')

    expect(router.currentRoute.value.name).toBe('telematics')
  })

  it('opens the profile for any signed-in user', async () => {
    const router = setup({ isSignedIn: () => true })

    await router.push('/profile')

    expect(router.currentRoute.value.name).toBe('profile')
  })

  it('waits for the session restore before deciding, so a reload stays on the page', async () => {
    let signedIn = false
    let finishRestore!: () => void
    const restore = new Promise<void>((resolve) => (finishRestore = resolve))
    const router = setup({
      restored: () => restore,
      isSignedIn: () => signedIn,
      permissions: ['vehicle:read'],
    })

    const navigation = router.push('/vehicles')
    // Later, the restore signs the user back in from the cookie, then finishes.
    await new Promise((resolve) => setTimeout(resolve, 20))
    signedIn = true
    finishRestore()
    await navigation

    expect(router.currentRoute.value.name).toBe('vehicles')
  })

  it('shows the login page at once, without waiting for the restore (the wake-up note must show)', async () => {
    const router = setup({ restored: () => new Promise(() => {}) })

    await router.push('/login')

    expect(router.currentRoute.value.name).toBe('login')
  })

  it('sends a signed-in user away from the login page to the dashboard', async () => {
    const router = setup({ isSignedIn: () => true, permissions: ['dashboard:read'] })

    await router.push('/login')

    expect(router.currentRoute.value.name).toBe('dashboard')
  })

  it('shows the not-found page for an unknown address, signed in or not', async () => {
    const router = setup()

    await router.push('/no/such/page')

    expect(router.currentRoute.value.name).toBe('notFound')
  })
})
