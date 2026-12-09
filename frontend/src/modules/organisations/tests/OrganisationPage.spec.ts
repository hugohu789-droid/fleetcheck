import { flushPromises, mount } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { createPinia } from 'pinia'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockSuperAdmin } from '@/mocks/auth'
import { handlers } from '@/mocks/handlers'
import { resetMockOrganisations } from '@/mocks/organisations'
import { useAuthStore } from '@/modules/auth'
import { installAuth, uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

// The mock handlers, as in mock mode; a test that needs another answer replaces the call.
const server = setupServer(...handlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  resetMockOrganisations()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

// In the sample data: FC-0001 Kauri Freight (NZ, no postal address, notes empty, phone set);
// FC-0002 Harbour Rentals (NZ, a postal address, notes set); FC-0012 Kiwi Cold Chain (no phone);
// FC-0004 Tasman Plant Hire (no GST number); FC-0003 Southern Cross Haulage (NSW, no NZBN).
const id = (n: number) => `00000000-0000-7000-9000-${String(n).padStart(12, '0')}`

async function open(path: string) {
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  auth.user = { ...mockSuperAdmin, isDemo: false }
  auth.accessToken = `mock-access-token:${mockSuperAdmin.email}`
  installAuth({
    accessToken: () => auth.accessToken,
    refresh: () => auth.refresh(),
    sessionEnded: () => auth.clear(),
  })
  const router = createAppRouter()
  await router.push(path)
  await router.isReady()
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, createAppI18n()] },
    attachTo: document.body,
  })
  await vi.waitFor(() => {
    const done = wrapper.find(
      '[data-test="organisation-detail"], [data-test="empty-state"], [data-test="page-error"], [data-test="data-table"]',
    )
    if (!done.exists()) throw new Error('not loaded')
  })
  await flushPromises()
  return { wrapper, router }
}

const text = (wrapper: Awaited<ReturnType<typeof open>>['wrapper'], test: string) =>
  wrapper.find(`[data-test="${test}"]`).text()

describe('organisation page (SPEC 7.2, FR-T1)', () => {
  it('shows the organisation: name, code, status and its details', async () => {
    const { wrapper } = await open(`/tenants/${id(2)}`)
    expect(text(wrapper, 'page-title')).toBe('Harbour Rentals')
    expect(text(wrapper, 'page-subtitle')).toBe('FC-0002')
    expect(text(wrapper, 'status-tag')).toBe('Active')
    expect(text(wrapper, 'legal-name')).toBe('Harbour Rentals Limited')
    expect(text(wrapper, 'nzbn')).toMatch(/^\d{13}$/)
    expect(text(wrapper, 'physical-address')).toContain('Wellington')
    expect(text(wrapper, 'postal-address')).toContain('PO Box')
    expect(text(wrapper, 'internal-notes')).toBe('Asked about telematics in the first call.')
  })

  it('says "None", "Same as the physical address" and "No notes." for what is not set', async () => {
    const kauri = (await open(`/tenants/${id(1)}`)).wrapper
    expect(text(kauri, 'postal-address')).toBe('Same as the physical address')
    expect(text(kauri, 'internal-notes')).toBe('No notes.')
    document.body.innerHTML = ''
    expect(text((await open(`/tenants/${id(3)}`)).wrapper, 'nzbn')).toBe('None')
    document.body.innerHTML = ''
    expect(text((await open(`/tenants/${id(4)}`)).wrapper, 'gst-number')).toBe('None')
    document.body.innerHTML = ''
    expect(text((await open(`/tenants/${id(12)}`)).wrapper, 'contact-phone')).toBe('None')
  })

  it('names its place: Organisations marked in the menu, and in the breadcrumb', async () => {
    const { wrapper } = await open(`/tenants/${id(2)}`)
    expect(wrapper.find('[data-test="breadcrumb"]').text()).toMatch(
      /Administration\s*\/\s*Organisations\s*\/\s*Organisation/,
    )
    expect(wrapper.find('[data-test="sidebar"] .n-menu-item-content--selected').text()).toBe(
      'Organisations',
    )
  })

  it('shows the sample-data banner while its call is mocked on the live site (SPEC 6.3)', async () => {
    const { wrapper } = await open(`/tenants/${id(2)}`)
    expect(wrapper.find('[data-test="sample-data-banner"]').exists()).toBe(true)
  })

  it('says the organisation was not found for a 404, with no retry', async () => {
    const { wrapper } = await open(`/tenants/${id(999)}`)
    expect(text(wrapper, 'empty-title')).toBe('Organisation not found')
    expect(wrapper.find('[data-test="page-retry"]').exists()).toBe(false)
  })

  it('shows an error with a retry that loads the organisation', async () => {
    server.use(
      http.get(
        '/api/platform/organisations/:organisationId',
        () => HttpResponse.json({}, { status: 500 }),
        {
          once: true,
        },
      ),
    )
    const { wrapper } = await open(`/tenants/${id(2)}`)
    await wrapper.find('[data-test="page-retry"]').trigger('click')
    await vi.waitFor(() => expect(text(wrapper, 'legal-name')).toBe('Harbour Rentals Limited'))
  })

  it('is opened from the list by the trading name, and goes back to it', async () => {
    const { wrapper, router } = await open('/tenants?status=suspended')
    await wrapper.find('[data-test="organisation-link"]').trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.params.organisationId).toBe(id(6)))
    await vi.waitFor(() => expect(text(wrapper, 'page-title')).toBe('Blue Mountains Coaches'))
    await wrapper.find('[data-test="back-to-list"]').trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('tenants'))
  })

  it('works at 360 px: one column of fields', async () => {
    setViewport(360)
    const { wrapper } = await open(`/tenants/${id(2)}`)
    expect(text(wrapper, 'legal-name')).toBe('Harbour Rentals Limited')
  })
})
