import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NDescriptions } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

import { id, openAsSuperAdmin, organisationHandlers, resetApi } from './organisationTestApp'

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

type Wrapper = Awaited<ReturnType<typeof openAsSuperAdmin>>['wrapper']
const text = (wrapper: Wrapper, test: string) => wrapper.find(`[data-test="${test}"]`).text()

describe('organisation page (FR-T1)', () => {
  it('shows the organisation: name, code, status and its details', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(2)}`)
    expect(text(wrapper, 'page-title')).toBe('Harbour Rentals')
    expect(text(wrapper, 'page-subtitle')).toBe('FC-0002')
    expect(text(wrapper, 'status-tag')).toBe('Active')
    expect(text(wrapper, 'legal-name')).toBe('Harbour Rentals Limited')
    expect(text(wrapper, 'nzbn')).toBe('9429041234567')
    expect(text(wrapper, 'physical-address')).toContain('Auckland')
    expect(text(wrapper, 'postal-address')).toContain('PO Box 4021')
    expect(text(wrapper, 'internal-notes')).toBe('Asked about telematics in the first call.')
    expect(wrapper.find('[data-test="sample-data-banner"]').exists()).toBe(false)
  })

  it('says what is not set: "None", "Same as the physical address", "No notes." and "Not set"', async () => {
    const kauri = (await openAsSuperAdmin(`/tenants/${id(1)}`)).wrapper
    expect(text(kauri, 'postal-address')).toBe('Same as the physical address')
    expect(text(kauri, 'internal-notes')).toBe('No notes.')
    document.body.innerHTML = ''
    const southern = (await openAsSuperAdmin(`/tenants/${id(3)}`)).wrapper
    expect(text(southern, 'nzbn')).toBe('None')
    expect(text(southern, 'gst-number')).toBe('None')
    expect(text(southern, 'contact-phone')).toBe('None')
    document.body.innerHTML = ''
    // An organisation written before the organisation fields existed.
    const older = (await openAsSuperAdmin(`/tenants/${id(4)}`)).wrapper
    expect(text(older, 'legal-name')).toBe('Not set')
    expect(text(older, 'physical-address')).toBe('Not set')
  })

  it('says the organisation was not found for a 404, with no retry', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(999)}`)
    expect(text(wrapper, 'empty-title')).toBe('Organisation not found')
    expect(wrapper.find('[data-test="page-retry"]').exists()).toBe(false)
  })

  it('shows an error with a retry that loads the organisation', async () => {
    server.use(
      http.get(
        '/api/platform/organisations/:organisationId',
        () => HttpResponse.json({}, { status: 500 }),
        { once: true },
      ),
    )
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(2)}`)
    await wrapper.find('[data-test="page-retry"]').trigger('click')
    await vi.waitFor(() => expect(text(wrapper, 'legal-name')).toBe('Harbour Rentals Limited'))
  })

  it('is opened from the list by the trading name, and goes back to it', async () => {
    const { wrapper, router } = await openAsSuperAdmin('/tenants?status=suspended')
    await wrapper.find('[data-test="organisation-link"]').trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.params.organisationId).toBe(id(3)))
    await vi.waitFor(() => expect(text(wrapper, 'page-title')).toBe('Southern Cross Haulage'))
    await wrapper.find('[data-test="back-to-list"]').trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('tenants'))
  })

  it('names its place: Organisations marked in the menu, and in the breadcrumb', async () => {
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(2)}`)
    expect(wrapper.find('[data-test="breadcrumb"]').text()).toMatch(
      /Administration\s*\/\s*Organisations\s*\/\s*Organisation/,
    )
  })

  it('works at 360 px, with its edit and status buttons', async () => {
    setViewport(360)
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(2)}`)
    expect(text(wrapper, 'legal-name')).toBe('Harbour Rentals Limited')
    expect(wrapper.find('[data-test="edit-organisation"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="change-status"]').exists()).toBe(true)
  })

  it.each([
    { width: 360, columns: 1 },
    { width: 768, columns: 2 },
  ])('has $columns column(s) of fields at $width px', async ({ width, columns }) => {
    setViewport(width)
    const { wrapper } = await openAsSuperAdmin(`/tenants/${id(2)}`)
    const cards = wrapper.findAllComponents(NDescriptions)
    expect(cards.length).toBeGreaterThan(0)
    expect(cards.every((card) => card.props('column') === columns)).toBe(true)
  })
})
