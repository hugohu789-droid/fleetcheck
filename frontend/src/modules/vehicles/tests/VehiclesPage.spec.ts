import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import StatusTag from '@/shared/components/StatusTag.vue'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

import { openAs, openAsOrgAdmin, summary } from './vehicleTestApp'

// The vehicles endpoints have no mock handler (Demo v1 is built against the real API); each test answers
// the list call itself and keeps the queries it was sent.
let queries: URLSearchParams[] = []
let answer = [
  summary(),
  summary({
    id: 'v2',
    plate: 'KFT202',
    make: 'Toyota',
    model: 'Hilux',
    year: 2022,
    operationalStatus: 'off_road',
    complianceStatus: 'overdue',
    notRoadLegal: true,
    nextDue: {
      obligationName: 'WoF',
      status: 'overdue',
      dueDate: '2026-11-30',
      dueOdometerKm: null,
    },
  }),
]
const server = setupServer(
  ...handlers,
  http.get('/api/vehicles', ({ request }) => {
    const query = new URL(request.url).searchParams
    queries.push(query)
    return HttpResponse.json({ items: answer, total: answer.length, page: 1, pageSize: 20 })
  }),
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  queries = []
  answer = [summary()]
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const last = () => queries[queries.length - 1]!

const open = (path = '/vehicles') =>
  openAsOrgAdmin(
    path,
    '[data-test="data-table"], [data-test="data-cards"], [data-test="empty-state"], [data-test="page-error"]',
  )

const rowTexts = (wrapper: Awaited<ReturnType<typeof open>>['wrapper']) =>
  wrapper.findAll('tbody tr').map((row) => row.findAll('td').map((td) => td.text()))

describe('vehicles list (specs/vehicles.md, Demo v1, part 1)', () => {
  it('lists the vehicles with their status tags and next due item, each plate a link', async () => {
    const { wrapper } = await open()
    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Vehicles')
    expect(rowTexts(wrapper)).toEqual([
      ['KFT101', 'Isuzu FVR 900 (2019)', 'NZ', 'In service', 'Unknown', 'Nothing due'],
      [
        'KFT202',
        'Toyota Hilux (2022)',
        'NZ',
        'Off road',
        'OverdueNot road legal',
        'WoF: 30 Nov 2026',
      ],
    ])
    const link = wrapper.find('[data-test="vehicle-link"]')
    expect(link.attributes('href')).toBe('/vehicles/01937000-0000-7000-8000-000000000001')
    // Not road legal is red (docs/frontend.md, Statuses and colours).
    // Found from the root, which types the props; kept to the tags inside the part under test.
    const within = wrapper.find('tbody tr:nth-child(2)').element
    const tags = wrapper.findAllComponents(StatusTag).filter((tag) => within.contains(tag.element))
    expect(tags.map((tag) => [tag.props('label'), tag.props('type')])).toEqual([
      ['Off road', 'warning'],
      ['Overdue', 'error'],
      ['Not road legal', 'error'],
    ])
    // No sample-data banner: the page reads the real API.
    expect(wrapper.find('[data-test="sample-data-banner"]').exists()).toBe(false)
    expect(queries[0]!.get('sort')).toBe('plate')
  })

  it.each([
    [650, 'Road user charges: 650 km left'],
    [0, 'Road user charges: 0 km past the end'],
    [-120, 'Road user charges: 120 km past the end'],
    [null, 'Road user charges: 412,000 km'],
  ])('shows the distance item under the next due date (%s km left)', async (kmLeft, text) => {
    const nextDueDistance = {
      obligationName: 'Road user charges',
      status: 'due_soon',
      dueOdometerKm: 412000,
      kmLeft,
    }
    const nextDue = {
      obligationName: 'Certificate of Fitness',
      status: 'ok',
      dueDate: '2027-04-13',
      dueOdometerKm: null,
    }
    answer = [summary({ nextDue, nextDueDistance })]
    const { wrapper } = await open('/vehicles')
    expect(wrapper.text()).toContain('Certificate of Fitness: 13 Apr 2027')
    expect(wrapper.find('[data-test="next-due-distance"]').text()).toBe(text)

    answer = [summary({ nextDueDistance })]
    const { wrapper: alone } = await open('/vehicles')
    expect(alone.text()).not.toContain('Nothing due')
  })

  it('sends the filters, the sort and the page from the URL', async () => {
    await open(
      '/vehicles?operationalStatus=archived&complianceStatus=due_soon&notRoadLegal=true&sort=-nextDueDate&page=2',
    )
    const query = Object.fromEntries(last())
    expect(query).toEqual({
      page: '2',
      pageSize: '20',
      sort: '-nextDueDate',
      operationalStatus: 'archived',
      complianceStatus: 'due_soon',
      notRoadLegal: 'true',
    })
  })

  it('searches once typing pauses, from the first page', async () => {
    const { wrapper, router } = await open('/vehicles?page=2')
    await wrapper.find('[data-test="vehicle-search"] input').setValue('hilux')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ search: 'hilux' }))
    await vi.waitFor(() => expect(last().get('search')).toBe('hilux'))
  })

  it('filters to vehicles that are not road legal, and back', async () => {
    const { wrapper, router } = await open()
    await wrapper.find('[data-test="vehicle-not-road-legal"]').trigger('click')
    await vi.waitFor(() =>
      expect(router.currentRoute.value.query).toEqual({ notRoadLegal: 'true' }),
    )
    await wrapper.find('[data-test="vehicle-not-road-legal"]').trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({}))
  })

  it('filters to the vehicles assigned to the user, for a user linked to a driver only', async () => {
    const admin = await open()
    expect(admin.wrapper.find('[data-test="vehicle-assigned-to-me"]').exists()).toBe(false)
    admin.wrapper.unmount()

    const { wrapper, router } = await openAs(
      'Organisation User',
      '/vehicles',
      '[data-test="data-table"]',
    )
    await wrapper.find('[data-test="vehicle-assigned-to-me"]').trigger('click')
    await vi.waitFor(() =>
      expect(router.currentRoute.value.query).toEqual({ assignedToMe: 'true' }),
    )
    await vi.waitFor(() => expect(queries[queries.length - 1]?.get('assignedToMe')).toBe('true'))
  })

  it('sorts by compliance and by next due from the header buttons', async () => {
    const { wrapper, router } = await open()
    await wrapper.find('thead [data-test="sort-complianceStatus"]').trigger('click')
    await vi.waitFor(() =>
      expect(router.currentRoute.value.query).toEqual({ sort: 'complianceStatus' }),
    )
    await wrapper.find('thead [data-test="sort-nextDue"]').trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ sort: 'nextDueDate' }))
    expect(wrapper.find('thead [data-test="sort-vehicle"]').exists()).toBe(false)
  })

  it('shows the empty state when nothing matches', async () => {
    answer = []
    const { wrapper } = await open('/vehicles?search=none')
    expect(wrapper.find('[data-test="empty-title"]').text()).toBe('No vehicles match.')
  })

  it('shows an error with a retry that loads the list', async () => {
    server.use(
      http.get('/api/vehicles', () => HttpResponse.json({}, { status: 500 }), { once: true }),
    )
    const { wrapper } = await open()
    expect(wrapper.find('[data-test="page-error"]').exists()).toBe(true)
    await wrapper.find('[data-test="page-retry"]').trigger('click')
    await vi.waitFor(() => expect(wrapper.findAll('tbody tr')).toHaveLength(1))
  })

  it('shows cards titled by plate at 360 px', async () => {
    setViewport(360)
    const { wrapper } = await open()
    const cards = wrapper.findAll('[data-test="data-card"]')
    expect(cards).toHaveLength(1)
    expect(cards[0]!.find('.card-title').text()).toBe('KFT101')
    expect(cards[0]!.text()).toContain('In service')
  })
})
