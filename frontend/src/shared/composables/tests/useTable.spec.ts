import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { defineComponent, h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'

import { type TablePage, type TableQuery, useTable } from '../useTable'

type Load = (query: TableQuery<'status'>) => Promise<TablePage<string>>

async function setup(load: Load, path = '/list') {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/list', component: { render: () => null } }],
  })
  await router.push(path)
  let table!: ReturnType<typeof useTable<string, 'status'>>
  const Host = defineComponent(() => {
    table = useTable<string, 'status'>({ load, defaultSort: 'code', filters: ['status'] })
    return () => h('div')
  })
  mount(Host, { global: { plugins: [router] } })
  await flushPromises()
  return { router, table }
}

describe('useTable (docs/frontend.md, list pages)', () => {
  it('reads paging, sort and filters from the URL, with defaults', async () => {
    const queries: TableQuery<'status'>[] = []
    await setup(
      async (q) => (queries.push(q), { items: [], total: 0 }),
      '/list?page=3&sort=-code&status=active',
    )
    expect(queries).toEqual([
      { page: 3, pageSize: 20, sort: '-code', filters: { status: 'active' } },
    ])
  })

  it('falls back to the defaults for values that are not valid', async () => {
    const queries: TableQuery<'status'>[] = []
    await setup(
      async (q) => (queries.push(q), { items: [], total: 0 }),
      '/list?page=-1&pageSize=500',
    )
    expect(queries[0]).toMatchObject({ page: 1, pageSize: 20 })
  })

  it('writes changes to the URL, leaves defaults out, and goes back to page 1 on a new filter', async () => {
    const { router, table } = await setup(async () => ({ items: ['a'], total: 1 }), '/list?page=4')
    await table.setFilter('status', 'trial')
    await flushPromises()
    expect(router.currentRoute.value.query).toEqual({ status: 'trial' })
    await table.setSort('-code')
    await table.setPage(2)
    await flushPromises()
    expect(router.currentRoute.value.query).toEqual({ status: 'trial', sort: '-code', page: '2' })
    await table.setSort('code')
    await flushPromises()
    expect(router.currentRoute.value.query).toEqual({ status: 'trial' })
  })

  it('shows only the latest answer when an earlier, slower one comes back last', async () => {
    const pending: Array<(page: TablePage<string>) => void> = []
    const { table } = await setup(() => new Promise((resolve) => pending.push(resolve)))
    await table.setPage(2)
    await flushPromises()
    expect(pending).toHaveLength(2)

    pending[1]!({ items: ['page 2'], total: 40 })
    await flushPromises()
    pending[0]!({ items: ['page 1'], total: 40 })
    await flushPromises()
    expect(table.rows.value).toEqual(['page 2'])
    expect(table.loading.value).toBe(false)
  })

  it('reports a failed load, and a retry that works clears it', async () => {
    let fail = true
    const { table } = await setup(async () => {
      if (fail) throw new Error('down')
      return { items: ['a'], total: 1 }
    })
    expect(table.failed.value).toBe(true)
    fail = false
    await table.reload()
    expect(table.failed.value).toBe(false)
    expect(table.rows.value).toEqual(['a'])
  })
})
