import { useTable } from '@/shared/composables/useTable'

import { listTodos } from '../api/todos'
import { todoStatuses, type Todo, type TodoStatus } from '../types'

/**
 * The To-dos page's list (specs/todos.md, Demo v1): the tab (status), sort and paging in the URL. A missing or unknown
 * status is the open tab.
 */
export function useTodos() {
  const table = useTable<Todo, 'status'>({
    defaultSort: 'dueDate',
    filters: ['status'],
    load: async ({ page, pageSize, sort, filters }) => {
      const list = await listTodos({ page, pageSize, sort, status: statusOf(filters.status) })
      // The contract types integers as number or string (.NET's number handling); the API sends numbers.
      return { items: list.items, total: Number(list.total) }
    },
  })
  return { ...table, status: () => statusOf(table.query.value.filters.status) }
}

function statusOf(value: string | undefined): TodoStatus {
  return todoStatuses.find((s) => s === value) ?? 'open'
}
