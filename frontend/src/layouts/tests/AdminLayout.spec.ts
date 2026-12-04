import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterEach, describe, expect, it } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { useThemeStore } from '@/app/theme'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

async function mountApp() {
  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)
  // The layout is only shown to a signed-in user (the route guard); here the Org Admin of Kauri Freight.
  useAuthStore(pinia).user = mockUser(mockDemoAccounts[0]!)
  const router = createAppRouter()
  router.push('/')
  await router.isReady()
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, createAppI18n()] },
    attachTo: document.body,
  })
  await flushPromises()
  return { wrapper, pinia }
}

describe('AdminLayout', () => {
  afterEach(() => {
    resetMedia()
    document.body.innerHTML = ''
  })

  it('shows the sidebar with the menu on desktop', async () => {
    setViewport(1280)
    const { wrapper } = await mountApp()

    expect(wrapper.find('[data-test="sidebar"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="open-menu"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="sidebar"]').text()).toContain('Dashboard')
    expect(wrapper.text()).toContain('Welcome to FleetCheck')
  })

  it('shows no "Mock data" badge when mock mode is off', async () => {
    const { wrapper } = await mountApp()

    expect(wrapper.find('[data-test="mock-badge"]').exists()).toBe(false)
  })

  it('replaces the sidebar with a menu button at 360 px (NFR-1)', async () => {
    setViewport(360)
    const { wrapper } = await mountApp()

    expect(wrapper.find('[data-test="sidebar"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="open-menu"]').exists()).toBe(true)
  })

  it('switches to the dark theme from the header switch', async () => {
    const { wrapper, pinia } = await mountApp()
    const theme = useThemeStore(pinia)
    expect(theme.isDark).toBe(false)

    await wrapper.find('[data-test="theme-switch"]').trigger('click')

    expect(theme.preference).toBe('dark')
    expect(theme.isDark).toBe(true)
  })
})
