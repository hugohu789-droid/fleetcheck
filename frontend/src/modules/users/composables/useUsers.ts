import { useTable } from '@/shared/composables/useTable'

import { listUsers } from '../api/users'
import type { User, UserStatus } from '../types'

/** The Org Admin's user list (FR-U1): search, status and role filters, sort and paging in the URL. */
export function useUsers() {
  return useTable<User, 'search' | 'status' | 'role'>({
    defaultSort: 'displayName',
    filters: ['search', 'status', 'role'],
    load: async ({ page, pageSize, sort, filters }) => {
      const list = await listUsers({
        page,
        pageSize,
        sort,
        search: filters.search,
        status: filters.status as UserStatus | undefined,
        role: filters.role,
      })
      // The contract types integers as number or string (.NET's number handling); the API sends numbers.
      return { items: list.items, total: Number(list.total) }
    },
  })
}
