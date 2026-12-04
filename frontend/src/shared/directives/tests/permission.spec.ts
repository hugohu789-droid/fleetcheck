import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { defineComponent, h, nextTick, ref, withDirectives } from 'vue'

import { createPermissionDirective } from '@/shared/directives/permission'

function mountWith(granted: string[], codes: string | string[]) {
  const permissions = ref(new Set(granted))
  const value = ref<string | string[]>(codes)
  const permission = createPermissionDirective((code) => permissions.value.has(code))
  // <div><button v-permission="value">Edit</button></div>
  const component = defineComponent({
    setup: () => () =>
      h('div', [
        withDirectives(h('button', { 'data-test': 'button' }, 'Edit'), [[permission, value.value]]),
      ]),
  })
  const wrapper = mount(component)
  const display = () => (wrapper.find('[data-test="button"]').element as HTMLElement).style.display
  return { permissions, value, display }
}

describe('v-permission', () => {
  it('hides the element from a user without the permission', () => {
    expect(mountWith(['vehicle:read'], 'vehicle:write').display()).toBe('none')
  })

  it('shows the element to a user with the permission', () => {
    expect(mountWith(['vehicle:write'], 'vehicle:write').display()).toBe('')
  })

  it('with a list, any one of the permissions is enough', () => {
    expect(
      mountWith(['device:manage'], ['telematics_provider:manage', 'device:manage']).display(),
    ).toBe('')
  })

  it('an empty list needs no permission, as in the menu and the route guard', () => {
    expect(mountWith([], []).display()).toBe('')
  })

  it('follows the permissions when they change (sign-in, sign-out)', async () => {
    const { permissions, display } = mountWith([], 'vehicle:write')

    permissions.value = new Set(['vehicle:write'])
    await nextTick()
    expect(display()).toBe('')

    permissions.value = new Set()
    await nextTick()
    expect(display()).toBe('none')
  })

  it('follows a new value', async () => {
    const { value, display } = mountWith(['vehicle:read'], 'vehicle:read')

    value.value = 'vehicle:write'
    await nextTick()

    expect(display()).toBe('none')
  })
})
