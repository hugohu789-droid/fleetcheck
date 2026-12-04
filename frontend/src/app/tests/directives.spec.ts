import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { describe, expect, it } from 'vitest'
import { defineComponent, h, nextTick, resolveDirective, withDirectives } from 'vue'

import { appDirectives } from '@/app/directives'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'

// main.ts installs appDirectives; this checks that it registers v-permission against the auth store.
describe('appDirectives', () => {
  it('registers v-permission for the signed-in user', async () => {
    const pinia = createPinia()
    // <button v-permission="'user:write'">, resolved by name as a template does.
    const component = defineComponent({
      setup: () => () =>
        withDirectives(h('button', { 'data-test': 'button' }, 'Edit'), [
          [resolveDirective('permission')!, 'user:write'],
        ]),
    })
    const wrapper = mount(component, { global: { plugins: [pinia, appDirectives(pinia)] } })
    const display = () =>
      (wrapper.find('[data-test="button"]').element as HTMLElement).style.display
    expect(display()).toBe('none') // Nobody signed in.

    useAuthStore(pinia).user = mockUser(mockDemoAccounts[0]!) // The Org Admin may write users.
    await nextTick()

    expect(display()).toBe('')
  })
})
