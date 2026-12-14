import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'

import { createAppI18n } from '@/app/i18n'

import SampleDataBanner from '../SampleDataBanner.vue'

vi.mock('@/mocks/live/endpoints', () => ({
  isLiveMocked: (endpoint: string) => endpoint === 'GET /api/listed',
}))

describe('SampleDataBanner (SPEC 6.3)', () => {
  it.each([
    { endpoints: ['GET /api/built', 'GET /api/listed'], shown: true },
    { endpoints: ['GET /api/built'], shown: false },
  ])('is shown only while a call of the page is mocked: $endpoints', ({ endpoints, shown }) => {
    const wrapper = mount(SampleDataBanner, {
      props: { endpoints },
      global: { plugins: [createAppI18n()] },
    })
    expect(wrapper.find('[data-test="sample-data-banner"]').exists()).toBe(shown)
  })
})
