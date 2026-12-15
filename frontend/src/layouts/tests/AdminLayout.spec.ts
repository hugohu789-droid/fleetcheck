import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterEach, describe, expect, it, vi } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { useThemeStore } from '@/app/theme'
import { mockDemoAccounts, mockSuperAdmin, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { resetMedia, setSystemPrefersDark, setViewport } from '@/shared/testing/matchMedia'

type Role = 'Organisation Admin' | 'Organisation User' | 'Super Admin'

async function mountApp({
  path = '/',
  role = 'Organisation Admin' as Role,
  isDemo = true,
}: { path?: string; role?: Role; isDemo?: boolean } = {}) {
  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)
  // The layout is only shown to a signed-in user (the route guard). Organisation A's accounts belong
  // to Kauri Freight; the mock-only Super Admin (SPEC 6.3), to none.
  const account = mockDemoAccounts.find((a) => a.role === role)
  useAuthStore(pinia).user = { ...(account ? mockUser(account) : mockSuperAdmin), isDemo }
  const router = createAppRouter()
  await router.push(path)
  await router.isReady()
  const i18n = createAppI18n()
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, i18n] },
    attachTo: document.body,
  })
  await flushPromises()
  return { wrapper, pinia, router, i18n }
}

// Naive UI renders dropdown menus in <body>, outside the wrapper.
async function openDropdown(
  wrapper: Awaited<ReturnType<typeof mountApp>>['wrapper'],
  trigger: string,
) {
  await wrapper.find(`[data-test="${trigger}"]`).trigger('click')
  await flushPromises()
}
// The breadcrumb's items, without the separators Naive UI draws between them.
const crumbs = (wrapper: Awaited<ReturnType<typeof mountApp>>['wrapper']) =>
  wrapper.findAll('[data-test="breadcrumb"] .n-breadcrumb-item__link').map((item) => item.text())
const inBody = (selector: string) => document.body.querySelector<HTMLElement>(selector)

describe('AdminLayout (docs/design-system.md, section 4)', () => {
  afterEach(() => {
    resetMedia()
    document.body.innerHTML = ''
  })

  describe('sidebar', () => {
    it('is shown from 1024 px, with the menu in its groups and the organisation in the context pill', async () => {
      setViewport(1024)
      const { wrapper } = await mountApp()

      const sidebar = wrapper.find('[data-test="sidebar"]')
      expect(sidebar.exists()).toBe(true)
      expect(wrapper.find('[data-test="open-menu"]').exists()).toBe(false)
      expect(sidebar.text()).toContain('Overview')
      expect(sidebar.text()).toContain('Fleet')
      expect(sidebar.text()).toContain('Vehicles')
      expect(sidebar.text()).not.toContain('Profile')
      expect(wrapper.find('[data-test="context"]').text()).toBe('Kauri Freight')
    })

    it('shows "Platform" in the context pill for the Super Admin, who belongs to no organisation', async () => {
      const { wrapper } = await mountApp({ role: 'Super Admin' })

      expect(wrapper.find('[data-test="context"]').text()).toBe('Platform')
    })

    it('collapses to icons and back from the button at its bottom', async () => {
      const { wrapper } = await mountApp()
      const collapse = () => wrapper.find('[data-test="collapse"]')
      expect(collapse().attributes('aria-label')).toBe('Collapse menu')

      await collapse().trigger('click')

      expect(collapse().attributes('aria-label')).toBe('Expand menu')
      expect(wrapper.find('[data-test="context"]').exists()).toBe(false)
      expect(wrapper.find('.n-menu--collapsed').exists()).toBe(true)
      // No group labels cut off at 64 px.
      expect(wrapper.find('[data-test="sidebar"]').text()).not.toContain('Overview')

      await collapse().trigger('click')
      expect(wrapper.find('[data-test="context"]').exists()).toBe(true)
      expect(wrapper.find('[data-test="sidebar"]').text()).toContain('Overview')
    })

    it('leaves out an entry whose page is not built yet', async () => {
      const { wrapper } = await mountApp()
      const link = (path: string) => wrapper.find(`[data-test="sidebar"] a[href="${path}"]`)
      expect(link('/announcements').exists()).toBe(false)
      expect(link('/vehicles').exists()).toBe(true)
      expect(wrapper.find('[data-test="sidebar"]').text()).not.toContain('Planned')
    })

    it('shows the demo banner above the page on a shared demo only', async () => {
      const { wrapper, pinia } = await mountApp()
      const banner = () => wrapper.find('[data-test="demo-banner"]')
      expect(banner().text()).toBe('Shared demo. Use sample data only. Changes may be reset.')

      const auth = useAuthStore(pinia)
      auth.user = { ...auth.user!, demoMode: false }
      await flushPromises()
      expect(banner().exists()).toBe(false)
    })

    it('shows the dial while collapsed, with the app name from i18n read out', async () => {
      const { wrapper, i18n } = await mountApp()
      await wrapper.find('[data-test="collapse"]').trigger('click')
      const mark = () => wrapper.find('[data-test="brand"] [role="img"]')
      expect(wrapper.find('[data-test="brand"]').text()).toBe('')
      expect(mark().attributes('aria-label')).toBe(i18n.global.t('app.name'))

      // Another name (a translation, say) is read out instead.
      i18n.global.mergeLocaleMessage('en', { app: { name: 'Waka' } })
      await flushPromises()
      expect(mark().attributes('aria-label')).toBe('Waka')
    })

    it('names each entry in a tooltip while collapsed, and opens it from its icon (section 4.1)', async () => {
      const { wrapper, router } = await mountApp()
      await wrapper.find('[data-test="collapse"]').trigger('click')
      // The entry's whole row: collapsed, its label link is hidden, so the click lands on the row.
      const vehicles = wrapper
        .find('[data-test="sidebar"] a[href="/vehicles"]')
        .element.closest('.n-menu-item-content')!

      vehicles.dispatchEvent(new MouseEvent('mouseenter'))
      await vi.waitFor(() => expect(inBody('.n-tooltip')?.textContent).toBe('Vehicles'))

      ;(vehicles as HTMLElement).click()
      await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('vehicles'))
    })

    it('gives the keyboard one named, visible link per entry, collapsed or not (NFR-4)', async () => {
      const { wrapper } = await mountApp()
      const links = () => wrapper.findAll('[data-test="sidebar"] .n-menu a')
      // Naive UI hides the label while collapsed (opacity 0), so no link may sit in it then.
      const inLabel = (el: Element) => el.closest('.n-menu-item-content-header') !== null

      expect(links().length).toBeGreaterThan(0)
      expect(links().every((a) => inLabel(a.element))).toBe(true)
      expect(wrapper.find('[data-test="sidebar"] a[href="/vehicles"]').text()).toBe('Vehicles')

      await wrapper.find('[data-test="collapse"]').trigger('click')
      expect(links().length).toBeGreaterThan(0)
      expect(links().some((a) => inLabel(a.element))).toBe(false)
      expect(
        wrapper.find('[data-test="sidebar"] a[href="/vehicles"]').attributes('aria-label'),
      ).toBe('Vehicles')
    })

    it('leaves this tab where it is on Ctrl-click, when the browser opens the link in a new tab', async () => {
      const { wrapper, router } = await mountApp()
      const link = wrapper.find('[data-test="sidebar"] a[href="/vehicles"]').element

      link.dispatchEvent(
        new MouseEvent('click', { bubbles: true, cancelable: true, ctrlKey: true }),
      )
      await flushPromises()

      expect(router.currentRoute.value.name).toBe('dashboard')
    })

    it.each([1023, 768, 360])(
      'becomes a drawer opened from the header below 1024 px (%i px)',
      async (width) => {
        setViewport(width)
        const { wrapper } = await mountApp()

        expect(wrapper.find('[data-test="sidebar"]').exists()).toBe(false)
        await wrapper.find('[data-test="open-menu"]').trigger('click')
        await vi.waitFor(() => expect(inBody('.n-drawer')?.textContent).toContain('Vehicles'))
        expect(inBody('.n-drawer [data-test="context"]')?.textContent?.trim()).toBe('Kauri Freight')
      },
    )

    it('closes the drawer once an entry is picked', async () => {
      setViewport(360)
      const { wrapper, router } = await mountApp()
      await wrapper.find('[data-test="open-menu"]').trigger('click')
      await vi.waitFor(() => expect(inBody('.n-drawer a[href="/vehicles"]')).not.toBeNull())

      inBody('.n-drawer a[href="/vehicles"]')!.closest<HTMLElement>('.n-menu-item-content')!.click()

      await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('vehicles'))
      await vi.waitFor(() => expect(inBody('.n-drawer')?.style.display).toBe('none'))
    })
  })

  describe('header', () => {
    it('puts the breadcrumb on the left, then the mode badge, theme menu and user menu in order', async () => {
      const { wrapper } = await mountApp({ path: '/vehicles' })

      const order = Array.from(
        wrapper.find('[data-test="header"]').element.querySelectorAll('[data-test]'),
      )
        .map((el) => el.getAttribute('data-test'))
        .filter((id) => ['breadcrumb', 'demo-badge', 'theme-menu', 'user-menu'].includes(id!))
      expect(order).toEqual(['breadcrumb', 'demo-badge', 'theme-menu', 'user-menu'])
      expect(crumbs(wrapper)).toEqual(['Fleet', 'Vehicles'])
    })

    it('shows only the page in the breadcrumb for the profile, which has no group', async () => {
      const { wrapper } = await mountApp({ path: '/profile' })

      expect(crumbs(wrapper)).toEqual(['Profile'])
    })

    it('shows the Demo tag for a demo account only, and no Mock data tag outside mock mode', async () => {
      const demo = await mountApp({ isDemo: true })
      expect(demo.wrapper.find('[data-test="demo-badge"]').text()).toBe('Demo')
      expect(demo.wrapper.find('[data-test="mock-badge"]').exists()).toBe(false)
      demo.wrapper.unmount()

      const real = await mountApp({ isDemo: false })
      expect(real.wrapper.find('[data-test="demo-badge"]').exists()).toBe(false)
    })

    it('sets Light, Dark or System from the theme menu, and shows the choice (NFR-2)', async () => {
      setSystemPrefersDark(false)
      const { wrapper, pinia } = await mountApp()
      const theme = useThemeStore(pinia)
      const icon = { light: 'lucide-sun', dark: 'lucide-moon', system: 'lucide-monitor' }

      for (const choice of ['dark', 'system', 'light'] as const) {
        await openDropdown(wrapper, 'theme-menu')
        inBody(`[data-test="theme-${choice}"]`)!.click()
        await flushPromises()
        expect(theme.preference).toBe(choice)
        // Dark only for Dark: the system setting here is light.
        expect(theme.isDark).toBe(choice === 'dark')
        expect(wrapper.find(`[data-test="theme-menu"] svg.${icon[choice]}`).exists()).toBe(true)
        // The open menu marks the current choice.
        await openDropdown(wrapper, 'theme-menu')
        expect(inBody(`[data-test="theme-${choice}"]`)!.getAttribute('aria-current')).toBe('true')
        await openDropdown(wrapper, 'theme-menu')
      }
    })

    it('shows the name and role, and opens Profile from the user menu', async () => {
      const { wrapper, router } = await mountApp({ role: 'Organisation User' })

      expect(wrapper.find('[data-test="user-name"]').text()).toBe('Oscar User')
      expect(wrapper.find('[data-test="user-role"]').text()).toBe('Organisation User')
      await openDropdown(wrapper, 'user-menu')
      expect(inBody('[data-test="sign-out"]')).not.toBeNull()
      inBody('[data-test="profile"]')!.click()

      await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('profile'))
    })

    it('keeps the role out of the header on a phone, where only the name fits', async () => {
      setViewport(360)
      const { wrapper } = await mountApp()

      expect(wrapper.find('[data-test="user-name"]').exists()).toBe(true)
      expect(wrapper.find('[data-test="user-role"]').exists()).toBe(false)
    })
  })

  it('shows the page in the content area, with its title', async () => {
    const { wrapper } = await mountApp()

    expect(wrapper.find('main [data-test="page-title"]').text()).toBe('Dashboard')
  })
})
