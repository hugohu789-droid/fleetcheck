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

// The mock handlers, as in mock mode; a test that needs another answer replaces the list call.
const server = setupServer(...handlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  resetMockOrganisations()
  uninstallAuth()
  resetMedia()
  vi.useRealTimers()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const listUrl = '/api/platform/organisations'

async function openList(path = '/tenants') {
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
    if (
      !wrapper
        .find(
          '[data-test="data-table"], [data-test="data-cards"], [data-test="empty-state"], [data-test="page-error"]',
        )
        .exists()
    ) {
      throw new Error('not loaded')
    }
  })
  await flushPromises()
  return { wrapper, router }
}

const cellTexts = (wrapper: Awaited<ReturnType<typeof openList>>['wrapper'], column: number) =>
  wrapper.findAll('tbody tr').map((row) => row.findAll('td')[column]?.text())

describe('organisations list (SPEC 7.2, FR-T1)', () => {
  it('shows the first page by code, with status, users and the subscription end date', async () => {
    const { wrapper } = await openList()
    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Organisations')
    expect(wrapper.findAll('tbody tr')).toHaveLength(20)
    expect(cellTexts(wrapper, 1).slice(0, 2)).toEqual(['FC-0001', 'FC-0002'])
    const first = wrapper
      .find('tbody tr')
      .findAll('td')
      .map((td) => td.text())
    expect(first).toEqual(['Kauri Freight', 'FC-0001', 'Active', 'NZ', '0 of 5', 'Does not end'])
    expect(cellTexts(wrapper, 5)[1]).toBe('28 Feb 2027')
  })

  it('shows the sample-data banner while the list call is mocked on the live site (SPEC 6.3)', async () => {
    const { wrapper } = await openList()
    expect(wrapper.find('[data-test="sample-data-banner"]').text()).toContain('Sample data')
  })

  it('filters by status from the URL and keeps the filter in the URL', async () => {
    const { wrapper, router } = await openList('/tenants?status=suspended')
    expect(cellTexts(wrapper, 0)).toEqual(['Blue Mountains Coaches', 'Canterbury Cranes'])
    expect(router.currentRoute.value.query).toEqual({ status: 'suspended' })
  })

  it('searches once typing pauses, from the first page', async () => {
    const { wrapper, router } = await openList('/tenants?page=2')
    const input = wrapper.find('[data-test="organisation-search"] input')
    await input.setValue('harbour')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ search: 'harbour' }))
    await vi.waitFor(() => expect(cellTexts(wrapper, 0)).toEqual(['Harbour Rentals']))
  })

  it('sorts by a column header, descending on the second click', async () => {
    const { wrapper, router } = await openList()
    const header = wrapper.findAll('thead th')[0]!
    await header.trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ sort: 'tradingName' }))
    await vi.waitFor(() => expect(cellTexts(wrapper, 0)[0]).toBe('Bay of Plenty Buses'))
    await wrapper.findAll('thead th')[0]!.trigger('click')
    await vi.waitFor(() =>
      expect(router.currentRoute.value.query).toEqual({ sort: '-tradingName' }),
    )
    await vi.waitFor(() => expect(cellTexts(wrapper, 0)[0]).toBe('Wellington Electrical'))
  })

  it('sorts from the header button, one sort per click (the way in for the keyboard, NFR-4)', async () => {
    const { wrapper, router } = await openList()
    const button = wrapper.find('thead [data-test="sort-tradingName"]')
    expect(button.element.tagName).toBe('BUTTON')
    expect(button.text()).toBe('Trading name')
    await button.trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ sort: 'tradingName' }))
    await wrapper.find('thead [data-test="sort-tradingName"]').trigger('click')
    await vi.waitFor(() =>
      expect(router.currentRoute.value.query).toEqual({ sort: '-tradingName' }),
    )
    // Columns that do not sort have no button.
    expect(wrapper.find('thead [data-test="sort-jurisdiction"]').exists()).toBe(false)
  })

  it('shows the empty state when nothing matches', async () => {
    const { wrapper } = await openList('/tenants?search=nothing-like-this')
    expect(wrapper.find('[data-test="empty-title"]').text()).toBe('No organisations match.')
  })

  it('shows an error with a retry that loads the list', async () => {
    server.use(http.get(listUrl, () => HttpResponse.json({}, { status: 500 }), { once: true }))
    const { wrapper } = await openList()
    expect(wrapper.find('[data-test="page-error"]').exists()).toBe(true)
    await wrapper.find('[data-test="page-retry"]').trigger('click')
    await vi.waitFor(() => expect(wrapper.findAll('tbody tr')).toHaveLength(20))
  })

  it('shows cards below 768 px, titled by trading name', async () => {
    setViewport(360)
    const { wrapper } = await openList('/tenants?status=suspended')
    const cards = wrapper.findAll('[data-test="data-card"]')
    expect(cards).toHaveLength(2)
    expect(cards[0]!.find('.card-title').text()).toBe('Blue Mountains Coaches')
    expect(cards[0]!.text()).toContain('Suspended')
  })
})
