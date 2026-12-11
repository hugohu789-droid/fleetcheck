import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'

import { listTodos } from '../api/todos'
import { useTodos } from '../composables/useTodos'

vi.mock('../api/todos', () => ({ listTodos: vi.fn() }))
const list = vi.mocked(listTodos)

async function setup(path: string) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/todos', component: { render: () => null } }],
  })
  await router.push(path)
  let todos!: ReturnType<typeof useTodos>
  const Host = defineComponent(() => {
    todos = useTodos()
    return () => h('div')
  })
  mount(Host, { global: { plugins: [router] } })
  await flushPromises()
  return { router, todos }
}

afterEach(() => list.mockReset())

describe('useTodos (specs/todos.md, Demo v1)', () => {
  it('loads the open tab by due date when the URL names no status', async () => {
    list.mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 20 })
    const { todos } = await setup('/todos')

    expect(list).toHaveBeenCalledWith({ page: 1, pageSize: 20, sort: 'dueDate', status: 'open' })
    expect(todos.status()).toBe('open')
  })

  it.each(['done', 'dismissed'])('loads the %s tab from the URL', async (status) => {
    list.mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 20 })
    const { todos } = await setup(`/todos?status=${status}`)

    expect(list).toHaveBeenCalledWith(expect.objectContaining({ status }))
    expect(todos.status()).toBe(status)
  })

  it('treats an unknown status as the open tab', async () => {
    list.mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 20 })
    const { todos } = await setup('/todos?status=everything')

    expect(list).toHaveBeenCalledWith(expect.objectContaining({ status: 'open' }))
    expect(todos.status()).toBe('open')
  })

  it('reads the total as a number, as the contract allows it to come as a string', async () => {
    list.mockResolvedValue({ items: [], total: '42' as unknown as number, page: 1, pageSize: 20 })
    const { todos } = await setup('/todos')

    expect(todos.total.value).toBe(42)
  })
})
