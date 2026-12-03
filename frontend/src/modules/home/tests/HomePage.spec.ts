import { mount } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { createAppI18n } from '@/app/i18n'
import { handlers } from '@/mocks/handlers'
import { mockHealth } from '@/mocks/health'
import HomePage from '@/modules/home/pages/HomePage.vue'
import type { ApiSchema } from '@/shared/api/types'

// The same MSW handlers as mock mode, so the tests also check that mock mode serves the page.
const server = setupServer(...handlers)

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => server.resetHandlers())
afterAll(() => server.close())

function mountPage() {
  return mount(HomePage, { global: { plugins: [createAppI18n()] } })
}

describe('HomePage', () => {
  it('shows the API version and an up database from /api/health', async () => {
    const wrapper = mountPage()

    await vi.waitFor(() => expect(wrapper.find('[data-test="health-version"]').exists()).toBe(true))
    expect(wrapper.find('[data-test="health-version"]').text()).toBe(mockHealth.version)
    expect(wrapper.find('[data-test="health-status"]').text()).toBe('OK')
    expect(wrapper.find('[data-test="health-database"]').text()).toBe('Up')
  })

  it('shows a degraded API when the database is down', async () => {
    const degraded: ApiSchema<'HealthDto'> = {
      status: 'degraded',
      version: '1.0.0',
      database: 'down',
    }
    server.use(http.get('/api/health', () => HttpResponse.json(degraded)))
    const wrapper = mountPage()

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="health-database"]').exists()).toBe(true),
    )
    expect(wrapper.find('[data-test="health-status"]').text()).toBe('Degraded')
    expect(wrapper.find('[data-test="health-database"]').text()).toBe('Down')
  })

  it('says the API could not be reached when the call fails', async () => {
    server.use(http.get('/api/health', () => HttpResponse.error()))
    const wrapper = mountPage()

    await vi.waitFor(() => expect(wrapper.find('[data-test="health-error"]').exists()).toBe(true))
    expect(wrapper.text()).toContain('The API could not be reached.')
  })
})
