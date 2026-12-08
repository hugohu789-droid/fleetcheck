import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'

import { createAppI18n } from '@/app/i18n'

import DemoAccountList from '../components/DemoAccountList.vue'

const account = (displayName: string, organisation: string) => ({
  email: `${displayName.toLowerCase()}@example.test`,
  displayName,
  role: 'Organisation User',
  organisation,
  password: 'not-a-secret',
})

describe('DemoAccountList (docs/design-system.md, section 7.1)', () => {
  it('groups the accounts by organisation, in the order they are listed', () => {
    // Every shared account belongs to an organisation (FR-A4); the case of an account with none, and its
    // "Platform" group, went with the old public Super Admin.
    const wrapper = mount(DemoAccountList, {
      props: {
        accounts: [account('Ada', 'Second'), account('Ben', 'First'), account('Cy', 'Second')],
        loading: false,
        failed: false,
        selectedEmail: null,
        signingInEmail: null,
        busy: false,
      },
      global: { plugins: [createAppI18n()] },
    })

    const groups = wrapper
      .findAll('[data-test="demo-group"]')
      .map((group) => [
        group.find('[data-test="demo-group-name"]').text(),
        group.findAll('[data-test="demo-account"]').map((card) => card.find('.name').text()),
      ])
    expect(groups).toEqual([
      ['Second', ['Ada', 'Cy']],
      ['First', ['Ben']],
    ])
  })
})
