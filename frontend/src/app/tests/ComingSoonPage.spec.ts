import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { describe, expect, it } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { brand } from '@/shared/brand'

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
  // The icon is the entry's own (app/menu.ts), named by lucide's class.
  it.each([
    ['/rules', 'Compliance rules', 'lucide-scale', 'Planned for the demo release, iteration I3.'],
    ['/usage', 'Usage', 'lucide-gauge', 'Planned for Release 2, iteration I7.'],
    ['/settings', 'Settings', 'lucide-settings', 'Planned for Release 3, iteration I11.'],
  ])(
    '%s shows the feature name, its icon and when it is planned',
    async (path, name, icon, planned) => {
      const wrapper = await open(path)

      expect(wrapper.find('[data-test="page-title"]').text()).toBe(name)
      const empty = wrapper.find('[data-test="coming-soon"]')
      expect(empty.find('[data-test="empty-title"]').text()).toBe('Coming soon')
      expect(empty.find('[data-test="empty-description"]').text()).toBe(
        `This part of ${brand.name} is not built yet. ${planned}`,
      )
      expect(empty.findAll('.icon svg').map((svg) => svg.classes())).toEqual([
        expect.arrayContaining([icon]),
      ])
    },
  )

  it('says only that the page is not built yet when no plan places it', async () => {
    const wrapper = await open('/telematics')

    expect(wrapper.find('[data-test="empty-description"]').text()).toBe(
      `This part of ${brand.name} is not built yet.`,
    )
    expect(wrapper.find('[data-test="coming-soon"] .icon svg').classes()).toContain(
      'lucide-radio-tower',
    )
  })
})
