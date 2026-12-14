import { flushPromises, mount } from '@vue/test-utils'
import { HttpResponse, http } from 'msw'
import { setupServer } from 'msw/node'
import { NSelect } from 'naive-ui'
import { createPinia } from 'pinia'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts } from '@/mocks/auth'
import { brand } from '@/shared/brand'

// specs/landing.md. The API answers through MSW; any call but the list of demo accounts fails the test.
const calls: string[] = []
const server = setupServer(
  http.all('*/api/*', ({ request }) => {
    calls.push(`${request.method} ${new URL(request.url).pathname}`)
    return HttpResponse.json(mockDemoAccounts)
  }),
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  calls.length = 0
  document.body.innerHTML = ''
})
afterAll(() => server.close())

async function open() {
  const router = createAppRouter()
  await router.push('/welcome')
  const wrapper = mount(App, {
    global: { plugins: [createPinia(), router, createAppI18n()] },
    attachTo: document.body,
  })
  await vi.waitFor(() => expect(wrapper.find('[data-test="welcome"]').exists()).toBe(true))
  await flushPromises()
  return { wrapper, router }
}
const at = (test: string) => `[data-test="${test}"]`

describe('the public page', () => {
  it('leads to the demo and to the form, says it is a shared demo, and links to the public source', async () => {
    const { wrapper } = await open()

    expect(wrapper.find('h1').text()).toBe(
      'Vehicle reminders and records for small New Zealand fleets.',
    )
    expect(wrapper.find(at('try-demo')).text()).toBe('Try the demo')
    expect(wrapper.find(at('try-demo')).attributes('href')).toBe('/login')
    expect(wrapper.find(at('register-interest')).text()).toBe('Register interest')
    expect(wrapper.find(at('demo-banner')).text()).toContain(
      'Shared demo. Use sample data only. Changes may be reset.',
    )
    expect(wrapper.findAll(at('feature'))).toHaveLength(3)
    expect(wrapper.find(at('source')).attributes('href')).toBe(
      'https://github.com/hugohu789-droid/fleetcheck',
    )
  })

  it('names no price and claims no approval, and says what the licence allows', async () => {
    const { wrapper } = await open()
    const text = wrapper.text()
    expect(text).not.toMatch(/\$|free forever|(?<!not )open source|certified/i)
    expect(text).toContain('Source available, not open source.')
    expect(text).toContain('any other use needs written permission first')
    expect(wrapper.find(at('licence')).attributes('href')).toBe(
      `${brand.sourceUrl}/blob/main/LICENSE`,
    )
    expect(wrapper.find(at('organisations')).attributes('href')).toBe(
      `${brand.sourceUrl}/blob/main/COMMERCIAL-LICENSING.md`,
    )
    expect(wrapper.find(at('third-party')).attributes('href')).toBe('/third-party-licences.txt')
    expect(text).toContain('not connected with or endorsed by NZTA')
  })

  it('offers no demo and shows no banner where demo mode is off', async () => {
    server.use(http.get('*/api/auth/demo-accounts', () => new HttpResponse(null, { status: 404 })))
    const { wrapper } = await open()
    await vi.waitFor(() => expect(wrapper.find(at('try-demo')).exists()).toBe(false))
    expect(wrapper.find(at('demo-banner')).exists()).toBe(false)
    expect(wrapper.find(at('to-sign-in')).attributes('href')).toBe('/login')
  })
})

describe('registering interest', () => {
  it('asks for what is missing, and writes no message', async () => {
    const { wrapper } = await open()
    await wrapper.find(`${at('interest-form')} form`).trigger('submit')
    await vi.waitFor(() => expect(wrapper.find(at('interest-form')).text()).toContain('Required.'))
    expect(wrapper.find(at('interest-draft')).exists()).toBe(false)
  })

  it('writes a message to copy, says it is not sent yet, and leaves sending to the visitor’s e-mail app', async () => {
    const { wrapper, router } = await open()
    await wrapper.find(`${at('interest-organisation')} input`).setValue('Sample Couriers')
    await wrapper.find(`${at('interest-email')} input`).setValue('sam@example.com')
    const selects = wrapper.find(at('interest-form')).findAllComponents(NSelect)
    selects[0]!.vm.$emit('update:value', '5-10')
    selects[1]!.vm.$emit('update:value', 'spreadsheet')
    await wrapper.find(`${at('interest-form')} form`).trigger('submit')

    await vi.waitFor(() => expect(wrapper.find(at('interest-text')).exists()).toBe(true))
    expect(wrapper.find(at('interest-text')).text()).toBe(
      [
        `Interest in ${brand.name} Early Access`,
        '',
        'Organisation: Sample Couriers',
        'Work email: sam@example.com',
        'Number of vehicles: 5 to 10',
        'How you keep track now: Spreadsheet',
      ].join('\n'),
    )
    expect(wrapper.find(at('interest-draft')).text()).toContain('Not sent yet')
    const mail = new URL(wrapper.find(at('interest-mail')).attributes('href')!)
    expect(mail.protocol + mail.pathname).toBe(`mailto:${brand.contactEmail}`)
    expect(mail.searchParams.get('subject')).toBe(`Interest in ${brand.name} Early Access`)
    expect(mail.searchParams.get('body')).toMatch(/^Organisation: Sample Couriers\r\nWork email: /)

    // Nothing left the page: no call, nothing in the address or in the browser's storage.
    expect(calls).toEqual(['GET /api/auth/demo-accounts'])
    expect(router.currentRoute.value.fullPath).toBe('/welcome')
    const stored = JSON.stringify({ ...localStorage }) + JSON.stringify({ ...sessionStorage })
    expect(stored).not.toContain('sam@example.com')
  })
})
