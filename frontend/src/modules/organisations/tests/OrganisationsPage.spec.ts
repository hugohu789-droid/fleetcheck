import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

import { openAsSuperAdmin, organisationHandlers, resetApi } from './organisationTestApp'

// The whole app per test; the file's first test also loads Naive UI, which in the full parallel run can
// take longer than Vitest's 5 s default. A time limit, not a wait.
vi.setConfig({ testTimeout: 15_000 })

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
const cellTexts = (wrapper: Wrapper, column: number) =>
  wrapper.findAll('tbody tr').map((row) => row.findAll('td')[column]?.text())

describe('organisations list (FR-T1)', () => {
  it('shows the organisations by code, with status, active users and no subscription yet', async () => {
    const { wrapper } = await openAsSuperAdmin('/tenants')
    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Organisations')
    expect(cellTexts(wrapper, 1)).toEqual(['FC-0001', 'FC-0002', 'FC-0003', 'FC-0004'])
    const first = wrapper
      .find('tbody tr')
      .findAll('td')
      .map((td) => td.text())
    expect(first).toEqual(['Kauri Freight', 'FC-0001', 'Active', 'NZ', '2', 'No subscription'])
    // Real data now: no sample-data banner.
    expect(wrapper.find('[data-test="sample-data-banner"]').exists()).toBe(false)
  })

  it('filters by status from the URL and keeps the filter in the URL', async () => {
    const { wrapper, router } = await openAsSuperAdmin('/tenants?status=suspended')
    expect(cellTexts(wrapper, 0)).toEqual(['Southern Cross Haulage'])
    expect(router.currentRoute.value.query).toEqual({ status: 'suspended' })
  })

  it('searches once typing pauses', async () => {
    const { wrapper, router } = await openAsSuperAdmin('/tenants')
    await wrapper.find('[data-test="organisation-search"] input').setValue('harbour')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ search: 'harbour' }))
    await vi.waitFor(() => expect(cellTexts(wrapper, 0)).toEqual(['Harbour Rentals']))
  })

  it('sorts by trading name from the header button, descending on the second click (NFR-4)', async () => {
    const { wrapper, router } = await openAsSuperAdmin('/tenants')
    // A button, so the keyboard reaches the sort; columns that do not sort have none.
    const button = wrapper.find('thead [data-test="sort-tradingName"]')
    expect(button.element.tagName).toBe('BUTTON')
    expect(button.text()).toBe('Trading name')
    expect(wrapper.find('thead [data-test="sort-jurisdiction"]').exists()).toBe(false)
    await button.trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ sort: 'tradingName' }))
    await vi.waitFor(() => expect(cellTexts(wrapper, 0)[0]).toBe('Blue Mountains Coaches'))
    await wrapper.find('thead [data-test="sort-tradingName"]').trigger('click')
    await vi.waitFor(() =>
      expect(router.currentRoute.value.query).toEqual({ sort: '-tradingName' }),
    )
    await vi.waitFor(() => expect(cellTexts(wrapper, 0)[0]).toBe('Southern Cross Haulage'))
  })

  it('shows the empty state when nothing matches', async () => {
    const { wrapper } = await openAsSuperAdmin('/tenants?search=nothing-like-this')
    expect(wrapper.find('[data-test="empty-title"]').text()).toBe('No organisations match.')
  })

  it('shows an error with a retry that loads the list', async () => {
    server.use(
      http.get('/api/platform/organisations', () => HttpResponse.json({}, { status: 500 }), {
        once: true,
      }),
    )
    const { wrapper } = await openAsSuperAdmin('/tenants')
    expect(wrapper.find('[data-test="page-error"]').exists()).toBe(true)
    await wrapper.find('[data-test="page-retry"]').trigger('click')
    await vi.waitFor(() => expect(wrapper.findAll('tbody tr')).toHaveLength(4))
  })

  it('shows cards at 360 px, titled by trading name, with the add button', async () => {
    setViewport(360)
    const { wrapper } = await openAsSuperAdmin('/tenants?status=suspended')
    const cards = wrapper.findAll('[data-test="data-card"]')
    expect(cards).toHaveLength(1)
    expect(cards[0]!.find('.card-title').text()).toBe('Southern Cross Haulage')
    expect(wrapper.find('[data-test="add-organisation"]').exists()).toBe(true)
  })
})
