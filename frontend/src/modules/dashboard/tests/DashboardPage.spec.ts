import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { useAuthStore } from '@/modules/auth'
import type { ApiSchema } from '@/shared/api/types'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'
import { brand } from '@/shared/brand'

type Dashboard = ApiSchema<'DashboardResponse'>

const vehicleId = '01937000-0000-7000-8000-000000000001'

const figures: Dashboard = {
  complianceCounts: { ok: 4, dueSoon: 2, overdue: 3, unknown: 1 },
  notRoadLegalCount: 1,
  dueByObligation: [
    { obligationCode: 'rego', obligationName: 'Registration', dueSoon: 0, overdue: 1 },
    { obligationCode: 'wof', obligationName: 'Warrant of Fitness', dueSoon: 2, overdue: 0 },
    { obligationCode: 'cof', obligationName: 'Certificate of Fitness', dueSoon: 0, overdue: 0 },
    { obligationCode: 'ruc', obligationName: 'Road user charges', dueSoon: 0, overdue: 2 },
  ],
  next30Days: [
    {
      date: '2026-12-01',
      vehicleId,
      plate: 'KFT101',
      obligationName: 'Registration',
      status: 'overdue',
    },
    {
      date: '2027-01-05',
      vehicleId,
      plate: 'KFT101',
      obligationName: 'Warrant of Fitness',
      status: 'due_soon',
    },
  ],
  driverLicences: { overdue: 1, dueSoon: 2 },
}

const todo: ApiSchema<'TodoResponse'> = {
  id: '01937000-0000-7000-8000-0000000000a1',
  title: 'Registration due 1 December 2026 for KFT101',
  source: 'due_item',
  priority: 'high',
  status: 'open',
  dueDate: '2026-12-01',
  vehicle: { id: vehicleId, plate: 'KFT101', assignedToMe: false },
  driver: null,
  assignee: null,
  completedBy: null,
  completedAt: null,
  rowVersion: 7,
}

// The dashboard is built against the real API (Demo v1): these tests answer its calls and keep the to-do queries.
let todoQueries: URLSearchParams[] = []
let dashboardStatus = 200
let answer = figures
const server = setupServer(
  ...handlers,
  http.get('/api/dashboard', () =>
    dashboardStatus === 200
      ? HttpResponse.json(answer)
      : HttpResponse.json({}, { status: dashboardStatus }),
  ),
  http.get('/api/todos', ({ request }) => {
    todoQueries.push(new URL(request.url).searchParams)
    return HttpResponse.json({ items: [todo], total: 1, page: 1, pageSize: 5 })
  }),
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  mounted.splice(0).forEach((w) => w.unmount())
  server.resetHandlers()
  todoQueries = []
  dashboardStatus = 200
  answer = figures
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const mounted: { unmount: () => void }[] = []
async function open(role = 'Organisation Admin', permissions?: string[]) {
  const app = await openAppAs(
    role,
    '/',
    '[data-test="dashboard-card-overdue"], [data-test="page-error"], [data-test="health-status"], [data-test="health-error"]',
    permissions,
  )
  mounted.push(app.wrapper)
  return app
}

describe('DashboardPage (specs/dashboard.md, Demo v1)', () => {
  it('shows a card per status with its count', async () => {
    const { wrapper } = await open()

    const count = (key: string) =>
      wrapper.find(`[data-test="dashboard-card-${key}"] [data-test="dashboard-count"]`).text()
    expect(['overdue', 'dueSoon', 'notRoadLegal', 'unknown', 'ok'].map(count)).toEqual([
      '3',
      '2',
      '1',
      '1',
      '4',
    ])
  })

  it.each([
    ['overdue', '/vehicles?complianceStatus=overdue'],
    ['dueSoon', '/vehicles?complianceStatus=due_soon'],
    ['notRoadLegal', '/vehicles?notRoadLegal=true'],
    ['unknown', '/vehicles?complianceStatus=unknown'],
    ['ok', '/vehicles?complianceStatus=ok'],
  ])('links the %s card to the Vehicles list with its filter (criterion 4)', async (key, href) => {
    const { wrapper } = await open()

    expect(wrapper.find(`[data-test="dashboard-card-${key}"]`).attributes('href')).toBe(href)
  })

  it('links the driver licences to the Drivers list with its filter, for who may see them', async () => {
    const { wrapper } = await open()
    const cards = wrapper.findAll('[data-test="dashboard-licences"] a')
    expect(cards.map((c) => [c.text(), c.attributes('href')])).toEqual([
      ['1Expired', '/drivers?licenceStatus=overdue'],
      ['2Due soon', '/drivers?licenceStatus=due_soon'],
    ])

    answer = { ...figures, driverLicences: null }
    const other = await open('Organisation User')
    expect(other.wrapper.find('[data-test="dashboard-licences"]').exists()).toBe(false)
  })

  it('lists due items by obligation and the next 30 days, each plate a link to the vehicle', async () => {
    const { wrapper } = await open()

    const rows = wrapper
      .findAll('[data-test="dashboard-by-obligation"] tbody tr')
      .map((r) => r.text())
    expect(rows).toEqual([
      'Registration01',
      'Warrant of Fitness20',
      'Certificate of Fitness00',
      'Road user charges02',
    ])
    const next = wrapper.findAll('[data-test="dashboard-next-30-days"] li')
    expect(next).toHaveLength(2)
    expect(next[0]!.text()).toContain('KFT101')
    expect(next[0]!.text()).toContain('Overdue')
    expect(next[0]!.find('a').attributes('href')).toBe(`/vehicles/${vehicleId}`)
  })

  it('shows the first five open to-dos with a link to the To-dos page', async () => {
    const { wrapper } = await open()

    expect(wrapper.find('[data-test="dashboard-todos"]').text()).toContain(todo.title)
    expect(wrapper.find('[data-test="dashboard-all-todos"]').attributes('href')).toBe('/todos')
    expect(Object.fromEntries(todoQueries[0]!)).toEqual({
      pageSize: '5',
      status: 'open',
      sort: 'dueDate',
    })
  })

  it('shows the figures to a role without to-dos or vehicles, and links to neither', async () => {
    const { wrapper } = await open('Organisation User', ['dashboard:read'])

    expect(wrapper.find('[data-test="page-error"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="dashboard-card-overdue"]').text()).toContain('3')
    expect(wrapper.find('[data-test="dashboard-next-30-days"]').text()).toContain('KFT101')
    expect(wrapper.find('[data-test="dashboard-all-todos"]').exists()).toBe(false)
    expect(todoQueries).toHaveLength(0)
    expect(wrapper.findAll('main a[href^="/vehicles"]')).toHaveLength(0)
    // A group, not a navigation area without links.
    expect(wrapper.find('.cards').element.tagName).toBe('DIV')
    expect(wrapper.find('.cards').attributes('role')).toBe('group')
  })

  it('reads the to-dos when the permission arrives while the page is open', async () => {
    const { wrapper } = await open('Organisation User', ['dashboard:read'])
    const auth = useAuthStore()

    auth.user = { ...auth.user!, permissions: ['dashboard:read', 'todo:read'] }

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="dashboard-todos"]').text()).toContain(todo.title),
    )
    expect(todoQueries).toHaveLength(1)
  })

  it('says so when it could not load', async () => {
    dashboardStatus = 500
    const { wrapper } = await open()

    expect(wrapper.find('[data-test="page-error"]').exists()).toBe(true)
  })

  it('works at 360 px', async () => {
    setViewport(360)
    const { wrapper } = await open()

    expect(wrapper.findAll('[data-test^="dashboard-card-"]')).toHaveLength(5)
  })

  it('keeps the system status page for a platform user, who has no organisation', async () => {
    const { wrapper } = await open('Super Admin')

    expect(wrapper.find('[data-test="dashboard-card-overdue"]').exists()).toBe(false)
    expect(wrapper.find('main [data-test="page-title"]').text()).toBe(`Welcome to ${brand.name}`)
  })
})
