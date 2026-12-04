import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { describe, expect, it, vi } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'

// Mock mode is a build-time constant, so this file replaces the config module.
vi.mock('@/shared/config', () => ({ useMock: true }))

describe('AdminLayout in mock mode', () => {
  it('shows the "Mock data" badge (SPEC 6.3)', async () => {
    const router = createAppRouter()
    router.push('/')
    await router.isReady()
    const wrapper = mount(App, { global: { plugins: [createPinia(), router, createAppI18n()] } })
    await flushPromises()

    expect(wrapper.find('[data-test="mock-badge"]').text()).toBe('Mock data')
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
