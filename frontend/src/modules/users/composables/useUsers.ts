import { useTable } from '@/shared/composables/useTable'

import type { User, UserSource, UserStatus } from '../types'

/** A user list (FR-U1) from `source`: search, status and role filters, sort and paging in the URL. */
export function useUsers(source: UserSource) {
  return useTable<User, 'search' | 'status' | 'role'>({
    defaultSort: 'displayName',
    filters: ['search', 'status', 'role'],
    load: async ({ page, pageSize, sort, filters }) => {
      const list = await source.list({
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
