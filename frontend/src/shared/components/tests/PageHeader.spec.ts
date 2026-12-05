import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { h } from 'vue'

import PageHeader from '../PageHeader.vue'

describe('PageHeader', () => {
  it('shows the title as the page heading, with the subtitle and actions when given', () => {
    const wrapper = mount(PageHeader, {
      props: { title: 'Vehicles', subtitle: 'All vehicles in Kauri Freight' },
      slots: { actions: () => h('button', 'Add vehicle') },
    })

    expect(wrapper.find('h1').text()).toBe('Vehicles')
    expect(wrapper.find('[data-test="page-subtitle"]').text()).toBe('All vehicles in Kauri Freight')
    expect(wrapper.find('[data-test="page-actions"] button').text()).toBe('Add vehicle')
  })

  it('leaves out the subtitle and the actions area when there are none', () => {
    const wrapper = mount(PageHeader, { props: { title: 'Vehicles' } })

    expect(wrapper.find('[data-test="page-subtitle"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="page-actions"]').exists()).toBe(false)
  })
})
