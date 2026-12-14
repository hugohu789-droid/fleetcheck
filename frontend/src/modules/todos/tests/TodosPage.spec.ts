import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import type { ApiSchema } from '@/shared/api/types'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'
import { formatDateTime } from '@/shared/utils/dates'
import { openAppAs } from '@/shared/testing/openApp'
import { brand } from '@/shared/brand'

type Todo = ApiSchema<'TodoResponse'>

const vehicleId = '01937000-0000-7000-8000-000000000001'

function todo(overrides: Partial<Todo> = {}): Todo {
  return {
    id: '01937000-0000-7000-8000-0000000000a1',
    title: 'WoF due 5 January 2027 for KFT101',
    source: 'due_item',
    priority: 'normal',
    status: 'open',
    dueDate: '2027-01-05',
    vehicle: { id: vehicleId, plate: 'KFT101', assignedToMe: false },
    driver: null,
    assignee: null,
    completedBy: null,
    completedAt: null,
    rowVersion: 7,
    ...overrides,
  }
}

// The to-dos are built against the real API (Demo v1): these tests answer the calls and keep what was sent.
let queries: URLSearchParams[] = []
let closes: { action: string; id: string; body: unknown }[] = []
let answer: Todo[] = [todo()]
let closeStatus = 200
const server = setupServer(
  ...handlers,
  http.get('/api/todos', ({ request }) => {
    queries.push(new URL(request.url).searchParams)
    return HttpResponse.json({ items: answer, total: answer.length, page: 1, pageSize: 20 })
  }),
  http.post('/api/todos/:id/:action', async ({ params, request }) => {
    closes.push({
      action: String(params.action),
      id: String(params.id),
      body: await request.json(),
    })
    if (closeStatus !== 200) {
      return HttpResponse.json(
        { type: 'urn:fleetcheck:problem:row-changed', title: 'Conflict', status: closeStatus },
        { status: closeStatus },
      )
    }
    answer = []
    return HttpResponse.json(todo({ status: params.action === 'done' ? 'done' : 'dismissed' }))
  }),
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  // Unmounted first, so a reload still running cannot send its request during the next test.
  mounted.splice(0).forEach((w) => w.unmount())
  server.resetHandlers()
  queries = []
  closes = []
  answer = [todo()]
  closeStatus = 200
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const loaded =
  '[data-test="data-table"], [data-test="data-cards"], [data-test="empty-state"], [data-test="page-error"]'
const mounted: { unmount: () => void }[] = []
async function open(path = '/todos', role = 'Organisation Admin', permissions?: string[]) {
  const app = await openAppAs(role, path, loaded, permissions)
  mounted.push(app.wrapper)
  return app
}
const last = () => Object.fromEntries(queries[queries.length - 1]!)

describe('TodosPage (specs/todos.md, Demo v1)', () => {
  it('names the vehicle without a link for a role that cannot see vehicles', async () => {
    const { wrapper } = await open('/todos', 'Organisation User', ['todo:read'])

    const cells = wrapper.findAll('tbody tr')[0]!.findAll('td')
    expect(cells[1]!.text()).toBe('KFT101')
    expect(wrapper.find('[data-test="todo-vehicle"]').exists()).toBe(false)
  })

  it('offers a user who does not edit vehicles the buttons only on their own vehicles', async () => {
    answer = [
      todo({ vehicle: { id: vehicleId, plate: 'KFT101', assignedToMe: true } }),
      todo({ id: 'other', vehicle: { id: vehicleId, plate: 'KFT102', assignedToMe: false } }),
    ]
    const { wrapper } = await open('/todos', 'Organisation User', [
      'todo:read',
      'todo:write',
      'vehicle:read',
    ])

    const rows = wrapper.findAll('tbody tr')
    expect(rows.map((r) => r.find('[data-test="todo-done"]').exists())).toEqual([true, false])
    expect(rows.map((r) => r.find('[data-test="todo-dismiss"]').exists())).toEqual([true, false])
    expect(rows[1]!.text()).toContain('Vehicle not assigned to you')
  })

  it('lists the open to-dos by due date, each with its vehicle link, due date and priority', async () => {
    const { wrapper } = await open()

    expect(last()).toMatchObject({ status: 'open', sort: 'dueDate' })
    const text = wrapper.find('[data-test="data-table"]').text()
    expect(text).toContain('WoF due 5 January 2027 for KFT101')
    expect(text).toContain('Normal')
    expect(wrapper.find('[data-test="todo-vehicle"]').attributes('href')).toBe(
      `/vehicles/${vehicleId}`,
    )
  })

  it.each([
    ['todo-done', 'done', 'Marked done.'],
    ['todo-dismiss', 'dismiss', 'Dismissed.'],
  ])(
    '%s closes the to-do with its row version and reloads the list',
    async (button, action, notice) => {
      const { wrapper } = await open()
      const before = queries.length

      await wrapper.find(`[data-test="${button}"]`).trigger('click')
      await flushPromises()

      await vi.waitFor(() =>
        expect(closes).toEqual([{ action, id: todo().id, body: { rowVersion: 7 } }]),
      )
      await vi.waitFor(() => expect(queries.length).toBeGreaterThan(before))
      expect(document.body.textContent).toContain(notice)
      await vi.waitFor(() => expect(wrapper.find('[data-test="empty-state"]').exists()).toBe(true))
    },
  )

  it('says the to-do changed when the server answers 409, and reloads', async () => {
    closeStatus = 409
    const { wrapper } = await open()
    const before = queries.length

    await wrapper.find('[data-test="todo-done"]').trigger('click')
    await flushPromises()

    await vi.waitFor(() =>
      expect(document.body.textContent).toContain('This to-do changed or was closed'),
    )
    await vi.waitFor(() => expect(queries.length).toBeGreaterThan(before))
  })

  it('shows the done tab from the URL, with who closed each and no buttons', async () => {
    answer = [
      todo({
        status: 'done',
        completedAt: '2026-12-12T01:00:00Z',
        completedBy: { id: 'u1', displayName: 'Mere Tane' },
      }),
      todo({ id: 'other', status: 'done', completedAt: '2026-12-11T01:00:00Z', completedBy: null }),
    ]
    const { wrapper } = await open('/todos?status=done')

    expect(last()).toMatchObject({ status: 'done' })
    const text = wrapper.find('[data-test="data-table"]').text()
    expect(text).toContain(`${formatDateTime('2026-12-12T01:00:00Z')} by Mere Tane`)
    expect(text).toContain(`${formatDateTime('2026-12-11T01:00:00Z')} by ${brand.name}`)
    expect(wrapper.find('[data-test="todo-done"]').exists()).toBe(false)
  })

  it('switches tabs through the URL', async () => {
    const { wrapper, router } = await open()

    const tabs = wrapper.findAll('[data-test="todo-tabs"] .n-tabs-tab')
    expect(tabs.map((tab) => tab.text())).toEqual(['Open', 'Done', 'Dismissed'])
    await tabs[2]!.trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.query.status).toBe('dismissed')
    await vi.waitFor(() => expect(last()).toMatchObject({ status: 'dismissed' }))
  })

  it('works at 360 px: each to-do is a card with its vehicle, due date, priority and buttons', async () => {
    setViewport(360)
    const { wrapper } = await open()

    expect(wrapper.find('[data-test="data-table"]').exists()).toBe(false)
    const card = wrapper.find('[data-test="data-card"]')
    expect(card.text()).toContain('WoF due 5 January 2027 for KFT101')
    expect(card.find('[data-test="todo-vehicle"]').attributes('href')).toBe(
      `/vehicles/${vehicleId}`,
    )
    expect(card.find('[data-test="todo-done"]').exists()).toBe(true)
    expect(card.find('[data-test="todo-dismiss"]').exists()).toBe(true)
    expect(wrapper.findAll('[data-test="todo-tabs"] .n-tabs-tab')).toHaveLength(3)
  })

  it('shows the empty state when nothing is open', async () => {
    answer = []
    const { wrapper } = await open()

    expect(wrapper.find('[data-test="empty-state"]').text()).toContain('Nothing to do right now.')
  })
})
