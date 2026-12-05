import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { describe, expect, it, vi } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'

// Mock mode is a build-time constant, so this file replaces the config module.
vi.mock('@/shared/config', () => ({ useMock: true }))

async function mountAt(path: string) {
  const pinia = createPinia()
  // Every mock account is a demo account (mocks/auth.ts).
  useAuthStore(pinia).user = mockUser(mockDemoAccounts[0]!)
  const router = createAppRouter()
  await router.push(path)
  await router.isReady()
  const wrapper = mount(App, { global: { plugins: [pinia, router, createAppI18n()] } })
  await flushPromises()
  return wrapper
}

describe('AdminLayout in mock mode', () => {
  it('shows the "Mock data" badge (SPEC 6.3), not the Demo tag as well', async () => {
    const wrapper = await mountAt('/')

    expect(wrapper.find('[data-test="mock-badge"]').text()).toBe('Mock data')
    expect(wrapper.find('[data-test="demo-badge"]').exists()).toBe(false)
  })

  it('shows the badge on the login page (BlankLayout) too', async () => {
    const router = createAppRouter()
    router.push('/login')
    await router.isReady()
    const wrapper = mount(App, { global: { plugins: [createPinia(), router, createAppI18n()] } })
    await flushPromises()

    expect(wrapper.find('[data-test="mock-badge"]').text()).toBe('Mock data')
  })
})
