import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { describe, expect, it } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'

async function open(path: string) {
  const pinia = createPinia()
  useAuthStore(pinia).user = mockUser(mockDemoAccounts[0]!) // The Org Admin sees every page used here.
  const router = createAppRouter()
  await router.push(path)
  await router.isReady()
  const wrapper = mount(App, { global: { plugins: [pinia, router, createAppI18n()] } })
  await flushPromises()
  return wrapper
}

describe('Coming soon page (design-system section 6)', () => {
  it.each([
    ['/vehicles', 'Vehicles', 'Planned for the demo release, iteration I2.'],
    ['/maintenance', 'Maintenance', 'Planned for Release 2, iteration I7.'],
    ['/settings', 'Settings', 'Planned for Release 3, iteration I11.'],
  ])('%s shows the feature name, its icon and when it is planned', async (path, name, planned) => {
    const wrapper = await open(path)

    expect(wrapper.find('[data-test="page-title"]').text()).toBe(name)
    const empty = wrapper.find('[data-test="coming-soon"]')
    expect(empty.find('[data-test="empty-title"]').text()).toBe('Coming soon')
    expect(empty.find('[data-test="empty-description"]').text()).toBe(
      `This part of FleetCheck is not built yet. ${planned}`,
    )
    expect(empty.find('.icon svg').exists()).toBe(true)
  })
})
