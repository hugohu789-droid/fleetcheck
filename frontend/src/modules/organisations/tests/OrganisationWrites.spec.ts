import { flushPromises, type VueWrapper } from '@vue/test-utils'
import { HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NModal, NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia } from '@/shared/testing/matchMedia'

import TemporaryPasswordDialog from '../components/TemporaryPasswordDialog.vue'

import { api, id, openAsSuperAdmin, organisationHandlers, resetApi } from './organisationTestApp'

// The Super Admin's writes (FR-T1, FR-T5) through the pages, against answers shaped as the real API's.
vi.setConfig({ testTimeout: 20_000 })

const server = setupServer(...handlers, ...organisationHandlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  resetApi()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

// Drawers and dialogs are teleported to the body.
const inBody = (selector: string) => {
  const element = document.body.querySelector(selector)
  if (!element) throw new Error(`no ${selector}`)
  return element
}
const exists = (selector: string) => document.body.querySelector(selector) !== null

async function type(name: string, value: string) {
  const input = inBody(
    `[data-test="${name}"] input, [data-test="${name}"] textarea`,
  ) as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input'))
  input.dispatchEvent(new Event('blur'))
  await flushPromises()
}

async function select(wrapper: VueWrapper, name: string, value: string) {
  const input = (wrapper.findAllComponents(NSelect) as unknown as VueWrapper[]).find(
    (c) => c.attributes('data-test') === name,
  )
  if (!input) throw new Error(`no ${name}`)
  input.vm.$emit('update:value', value)
  await flushPromises()
}

async function click(selector: string) {
  ;(inBody(selector) as HTMLElement).click()
  await flushPromises()
}

async function fillNew() {
  await type('trading-name', ' Southern Haulage ')
  await type('legal-name', 'Southern Haulage Limited')
  await type('contact-name', 'Pat Contact')
  await type('contact-email', 'pat@example.com')
  await type('billing-email', 'accounts@example.com')
  await type('physical-line1', '1 Main Road')
  await type('physical-city', 'Auckland')
  await type('physical-postcode', '1010')
  await type('first-admin-name', 'First Admin')
  await type('first-admin-email', 'first@example.com')
}

describe('creating an organisation (FR-T5)', () => {
  it('sends the fields and the first admin, then shows the temporary password once', async () => {
    const { wrapper } = await openAsSuperAdmin('/tenants')
    await wrapper.find('[data-test="add-organisation"]').trigger('click')
    await flushPromises()
    await fillNew()
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).toEqual({
      tradingName: 'Southern Haulage',
      legalName: 'Southern Haulage Limited',
      nzbn: null,
      gstNumber: null,
      jurisdictionCode: 'NZ',
      timeZone: 'Pacific/Auckland',
      currency: 'NZD',
      internalNotes: null,
      primaryContact: { name: 'Pat Contact', email: 'pat@example.com', phone: null },
      billingEmail: 'accounts@example.com',
      physicalAddress: {
        line1: '1 Main Road',
        line2: null,
        city: 'Auckland',
        region: null,
        postcode: '1010',
        country: 'NZ',
      },
      postalAddress: null,
      firstAdmin: { email: 'first@example.com', displayName: 'First Admin' },
    })
    await vi.waitFor(() =>
      expect(inBody('[data-test="temporary-password"]').textContent?.trim()).toBe(
        'Tmp7pass9word2Kx',
      ),
    )
    expect(inBody('[data-test="password-dialog"]').textContent).toContain('shown only now')
    // The new organisation is in the list behind the dialog.
    await vi.waitFor(() => expect(wrapper.text()).toContain('Southern Haulage'))
  })

  it('fills in the time zone, currency and country when the jurisdiction is chosen', async () => {
    const { wrapper } = await openAsSuperAdmin('/tenants')
    await wrapper.find('[data-test="add-organisation"]').trigger('click')
    await flushPromises()
    await fillNew()
    await select(wrapper, 'jurisdiction', 'AU-NSW')
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    const body = api.sent[0]!.body as Record<string, unknown>
    expect([body.jurisdictionCode, body.timeZone, body.currency]).toEqual([
      'AU-NSW',
      'Australia/Sydney',
      'AUD',
    ])
    expect((body.physicalAddress as { country: string }).country).toBe('AU')
  })

  it('sends nothing while a required field is empty', async () => {
    const { wrapper } = await openAsSuperAdmin('/tenants')
    await wrapper.find('[data-test="add-organisation"]').trigger('click')
    await flushPromises()
    await click('[data-test="submit"]')
    await flushPromises()
    expect(api.sent).toHaveLength(0)
    expect(inBody('[data-test="tradingName-item"]').textContent).toContain('Required.')
  })

  it("shows the API's refusal of an email already used under the first admin's email", async () => {
    api.reply = HttpResponse.json(
      { status: 400, errors: { 'firstAdmin.email': ['This email is already used.'] } },
      { status: 400 },
    )
    const { wrapper } = await openAsSuperAdmin('/tenants')
    await wrapper.find('[data-test="add-organisation"]').trigger('click')
    await flushPromises()
    await fillNew()
    await click('[data-test="submit"]')

    await vi.waitFor(() =>
      expect(inBody('[data-test="firstAdmin.email-item"]').textContent).toContain(
        'This email is already used.',
      ),
    )
    expect(exists('[data-test="password-dialog"]')).toBe(false)
  })
})

describe('the temporary password dialog (FR-T5)', () => {
  async function createOne() {
    const { wrapper } = await openAsSuperAdmin('/tenants')
    await wrapper.find('[data-test="add-organisation"]').trigger('click')
    await flushPromises()
    await fillNew()
    await click('[data-test="submit"]')
    await vi.waitFor(() => expect(exists('[data-test="temporary-password"]')).toBe(true))
    return wrapper
  }

  it('says so when the browser refuses the copy, and keeps the password on screen', async () => {
    const writeText = vi.fn().mockRejectedValue(new Error('not allowed'))
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
    await createOne()

    await click('[data-test="copy-password"]')

    await vi.waitFor(() =>
      expect(document.body.textContent).toContain('The password could not be copied.'),
    )
    expect(writeText).toHaveBeenCalledWith('Tmp7pass9word2Kx')
    expect(inBody('[data-test="temporary-password"]').textContent?.trim()).toBe('Tmp7pass9word2Kx')
  })

  it('drops the password from the page once the dialog has closed', async () => {
    const wrapper = await createOne()

    await click('[data-test="password-done"]')
    // Test utils stub transitions, so the modal's after-leave (fired in a browser when the fade ends) is sent here.
    const dialog = wrapper.findComponent(TemporaryPasswordDialog)
    dialog.findComponent(NModal).vm.$emit('after-leave')
    await flushPromises()

    expect(dialog.props('created')).toBeNull()
  })
})

describe('editing an organisation (FR-T1)', () => {
  it('starts from the organisation and sends the version it read', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`)
    await wrapper.find('[data-test="edit-organisation"]').trigger('click')
    await flushPromises()
    expect((inBody('[data-test="trading-name"] input') as HTMLInputElement).value).toBe(
      'Kauri Freight',
    )
    expect(exists('[data-test="first-admin-email"]')).toBe(false)
    await type('trading-name', 'Kauri Freight and Logistics')
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).toMatchObject({
      tradingName: 'Kauri Freight and Logistics',
      rowVersion: 7,
    })
    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="page-title"]').text()).toBe('Kauri Freight and Logistics'),
    )
  })

  it('disables the submit button while saving, so the form cannot be sent twice', async () => {
    let release!: () => void
    api.hold = new Promise((resolve) => (release = resolve))
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`)
    await wrapper.find('[data-test="edit-organisation"]').trigger('click')
    await flushPromises()
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect((inBody('[data-test="submit"]') as HTMLButtonElement).disabled).toBe(true)
    release()
    await vi.waitFor(() =>
      expect((inBody('[data-test="submit"]') as HTMLButtonElement).disabled).toBe(false),
    )
    expect(api.sent).toHaveLength(1)
  })

  it('says someone else changed it on a 409 and reads it again', async () => {
    api.reply = HttpResponse.json(
      { status: 409, type: 'urn:fleetcheck:problem:row-changed' },
      { status: 409 },
    )
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`)
    await wrapper.find('[data-test="edit-organisation"]').trigger('click')
    await flushPromises()
    await click('[data-test="submit"]')
    await vi.waitFor(() =>
      expect(inBody('[data-test="form-error"]').textContent).toContain('Someone else changed'),
    )
  })
})

describe('changing the status (FR-T1)', () => {
  it('warns that suspending signs the users out, and sends the status, reason and version', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`)
    await wrapper.find('[data-test="change-status"]').trigger('click')
    await flushPromises()
    await select(wrapper, 'status-choice', 'suspended')
    expect(inBody('[data-test="status-warning"]').textContent).toContain('signed out')
    await type('status-reason', ' Unpaid invoice ')
    await click('[data-test="status-submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).toEqual({
      status: 'suspended',
      reason: 'Unpaid invoice',
      rowVersion: 7,
    })
    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="status-tag"]').text()).toBe('Suspended'),
    )
  })

  it('disables the submit button while saving, so the change cannot be sent twice', async () => {
    let release!: () => void
    api.hold = new Promise((resolve) => (release = resolve))
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`)
    await wrapper.find('[data-test="change-status"]').trigger('click')
    await flushPromises()
    await select(wrapper, 'status-choice', 'trial')
    await click('[data-test="status-submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect((inBody('[data-test="status-submit"]') as HTMLButtonElement).disabled).toBe(true)
    release()
    await vi.waitFor(() => expect(wrapper.find('[data-test="status-tag"]').text()).toBe('Trial'))
  })

  it('offers only the other statuses', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`)
    await wrapper.find('[data-test="change-status"]').trigger('click')
    await flushPromises()
    const choice = (wrapper.findAllComponents(NSelect) as unknown as VueWrapper[]).find(
      (c) => c.attributes('data-test') === 'status-choice',
    )!
    const offered = (choice.props() as { options: { value: string }[] }).options.map((o) => o.value)
    expect(offered).toEqual(['trial', 'suspended', 'cancelled'])
  })
})

describe('the size limit of photos (specs/maintenance-and-usage.md, "Vehicle log", task 3)', () => {
  it('is shown and changed where files are on, as a whole number from 1 to 10', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`, true)
    expect(wrapper.find('[data-test="max-file-size-shown"]').text()).toBe('1')
    await click('[data-test="edit-organisation"]')
    for (const wrong of ['0', '11', '1.5', '']) {
      await type('max-file-size', wrong)
      await click('[data-test="submit"]')
      expect(inBody('[data-test="maxFileSizeMb-item"]').textContent).toContain(
        'A whole number from 1 to 10.',
      )
    }
    expect(api.sent).toEqual([])
    await type('max-file-size', '3')
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).toMatchObject({ maxFileSizeMb: 3 })
    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="max-file-size-shown"]').text()).toBe('3'),
    )
  })

  it('is neither shown nor sent where files are off', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(1)}`)
    expect(wrapper.find('[data-test="max-file-size-shown"]').exists()).toBe(false)
    await click('[data-test="edit-organisation"]')
    expect(exists('[data-test="max-file-size"]')).toBe(false)
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).not.toHaveProperty('maxFileSizeMb')
  })
})
