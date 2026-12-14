import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'

import FormDrawer from '../FormDrawer.vue'

describe('FormDrawer (docs/frontend.md, Forms)', () => {
  afterEach(() => {
    document.body.innerHTML = ''
  })

  it.each([
    [
      'Escape',
      () =>
        document
          .querySelector('.n-drawer')!
          .dispatchEvent(
            new KeyboardEvent('keydown', { key: 'Escape', code: 'Escape', bubbles: true }),
          ),
    ],
    ['the close button', () => document.querySelector<HTMLElement>('.n-base-close')!.click()],
  ])('%s closes it (NFR-4)', async (_, close) => {
    const wrapper = mount(FormDrawer, {
      attachTo: document.body,
      props: { show: true, title: 'Add vehicle' },
    })
    await vi.waitFor(() => expect(document.querySelector('.n-drawer')).not.toBeNull())

    close()

    await vi.waitFor(() => expect(wrapper.emitted('update:show')).toEqual([[false]]))
    wrapper.unmount()
  })
})
