import { flushPromises, mount } from '@vue/test-utils'
import { delay, http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'

import App from '@/App.vue'
import { setupAuth } from '@/app/auth'
import { appDirectives } from '@/app/directives'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { palettes, useThemeStore } from '@/app/theme'
import { mockDemoAccounts, resetMockSession } from '@/mocks/auth'
import { handlers } from '@/mocks/handlers'
import { useAuthStore } from '@/modules/auth'
import { uninstallAuth } from '@/shared/api/http'

// The whole app as main.ts builds it, against the mock-mode handlers.
const server = setupServer(...handlers)

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => resetMockSession())
// Each test's app is unmounted, and what it set on <html> and <body> cleared, so no test sees another's.
const mounted: { unmount(): void }[] = []
afterEach(() => {
  mounted.splice(0).forEach((wrapper) => wrapper.unmount())
  server.resetHandlers()
  uninstallAuth()
  document.body.innerHTML = ''
  document.documentElement.removeAttribute('style')
  document.body.removeAttribute('style')
})
afterAll(() => server.close())

async function openApp(path: string) {
  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)
  // As a page load: the address first, then the router's own first navigation when the app mounts.
  window.history.replaceState(null, '', path)
  const router = createAppRouter()
  setupAuth(pinia, router)
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, createAppI18n(), appDirectives(pinia)] },
    attachTo: document.body,
  })
  mounted.push(wrapper)
  return { wrapper, router, pinia, auth: useAuthStore(pinia) }
}

async function signInAs(wrapper: Awaited<ReturnType<typeof openApp>>['wrapper'], role: string) {
  const index = mockDemoAccounts.findIndex((a) => a.role === role)
  await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-sign-in"]')).toHaveLength(4))
  await wrapper.findAll('[data-test="demo-sign-in"]')[index]!.trigger('click')
}

describe('navigation', () => {
  it('a visitor opening a page signs in and lands on that page, with their own menu', async () => {
    const { wrapper, router } = await openApp('/usage')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('login'))

    await signInAs(wrapper, 'Organisation User')

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('usage'))
    await flushPromises()
    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Usage')
    expect(wrapper.find('[data-test="coming-soon"]').text()).toContain('Coming soon')
    const menu = wrapper.find('[data-test="sidebar"]').text()
    expect(menu).toContain('Vehicles')
    expect(menu).not.toContain('Users')
  })

  it('a redirect to another site is ignored: the dashboard opens instead', async () => {
    const { wrapper, router } = await openApp('/login?redirect=//evil.example/')

    await signInAs(wrapper, 'Organisation Admin')

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('dashboard'))
  })

  it('a page the role does not include shows the 403 page', async () => {
    const { wrapper, router } = await openApp('/login')
    await signInAs(wrapper, 'Organisation User')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('dashboard'))

    await router.push('/users')
    await flushPromises()

    expect(router.currentRoute.value.name).toBe('forbidden')
    expect(wrapper.find('[data-test="forbidden"]').text()).toContain('No access')
    // Still a shared demo, also on a page without the menu (specs/demo-data.md).
    expect(wrapper.find('[data-test="demo-banner"]').exists()).toBe(true)
  })

  it('a password change the API asks for mid-session opens the profile page (FR-A1)', async () => {
    // An Org Admin reset this account's password while it was signed in: the API refuses every request but the
    // profile's, and the app takes the account there.
    const { wrapper, router, auth } = await openApp('/login')
    await signInAs(wrapper, 'Organisation User')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('dashboard'))
    server.use(
      http.get('/api/vehicles', () =>
        HttpResponse.json(
          { status: 403, type: 'urn:fleetcheck:problem:password-change-required' },
          { status: 403 },
        ),
      ),
    )

    await router.push({ name: 'vehicles' })

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('profile'))
    expect(auth.mustChangePassword).toBe(true)
  })

  it('an unknown address shows the not-found page', async () => {
    const { wrapper } = await openApp('/no/such/page')

    await vi.waitFor(() => expect(wrapper.find('[data-test="not-found"]').exists()).toBe(true))
    expect(wrapper.text()).toContain('Page not found')
  })

  it('says the demo is waking up while the session restore holds the first page', async () => {
    server.use(
      http.post('/api/auth/refresh', async () => {
        await delay(300)
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )
    const { wrapper, router } = await openApp('/vehicles')

    expect(wrapper.find('[data-test="starting"]').text()).toContain('30 seconds')

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('login'))
    await flushPromises()
    expect(wrapper.find('[data-test="starting"]').exists()).toBe(false)
  })
})

describe('theme on the document root', () => {
  it('sets the palette as CSS custom properties and switches them with the theme', async () => {
    const { pinia } = await openApp('/login')
    const root = document.documentElement.style
    const theme = useThemeStore(pinia)

    theme.setDark(false)
    await nextTick()
    expect(root.getPropertyValue('--fc-error-bg')).toBe(palettes.light.error.bg)
    expect(root.getPropertyValue('--fc-page')).toBe(palettes.light.page)
    expect(root.colorScheme).toBe('light')

    theme.setDark(true)
    await nextTick()
    expect(root.getPropertyValue('--fc-error-bg')).toBe(palettes.dark.error.bg)
    expect(root.getPropertyValue('--fc-page')).toBe(palettes.dark.page)
    expect(root.colorScheme).toBe('dark')

    // And back: the light values are written again, not left over from an earlier app.
    theme.setDark(false)
    await nextTick()
    expect(root.getPropertyValue('--fc-error-bg')).toBe(palettes.light.error.bg)
    expect(root.colorScheme).toBe('light')
  })

  it('passes the palette and fonts to Naive UI, whose global style paints the body', async () => {
    const { pinia } = await openApp('/login')
    const theme = useThemeStore(pinia)
    const body = document.body.style
    // jsdom reports colours as rgb(); convert the palette's hex to compare.
    const rgb = (hex: string) =>
      `rgb(${[1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16)).join(', ')})`

    theme.setDark(false)
    await vi.waitFor(() => expect(body.backgroundColor).toBe(rgb(palettes.light.page)))
    expect(body.color).toBe(rgb(palettes.light.text))
    expect(body.fontFamily).toMatch(/^"Inter Variable", Inter,/)
    expect(body.fontSize).toBe('14px')

    theme.setDark(true)
    await vi.waitFor(() => expect(body.backgroundColor).toBe(rgb(palettes.dark.page)))
    expect(body.color).toBe(rgb(palettes.dark.text))

    theme.setDark(false)
    await vi.waitFor(() => expect(body.backgroundColor).toBe(rgb(palettes.light.page)))
  })
})
