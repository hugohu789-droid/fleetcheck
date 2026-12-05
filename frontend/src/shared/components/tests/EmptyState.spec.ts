import { mount } from '@vue/test-utils'
import { Truck } from 'lucide-vue-next'
import { describe, expect, it } from 'vitest'
import { h } from 'vue'

import EmptyState from '../EmptyState.vue'

describe('EmptyState', () => {
  it('shows the icon, title, description and actions', () => {
    const wrapper = mount(EmptyState, {
      props: { icon: Truck, title: 'No vehicles yet', description: 'Add your first vehicle.' },
      slots: { default: () => h('button', 'Add vehicle') },
    })

    // The icon is decoration: hidden from screen readers, which read the title.
    expect(wrapper.find('.icon').attributes('aria-hidden')).toBe('true')
    expect(wrapper.find('.icon svg').exists()).toBe(true)
    expect(wrapper.find('[data-test="empty-title"]').text()).toBe('No vehicles yet')
    expect(wrapper.find('[data-test="empty-description"]').text()).toBe('Add your first vehicle.')
    expect(wrapper.find('button').text()).toBe('Add vehicle')
  })

  it('needs only a title', () => {
    const wrapper = mount(EmptyState, { props: { title: 'Nothing here' } })

    expect(wrapper.find('.icon').exists()).toBe(false)
    expect(wrapper.find('[data-test="empty-description"]').exists()).toBe(false)
  })
})
