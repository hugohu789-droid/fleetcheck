import { useTable } from '@/shared/composables/useTable'

import { listDrivers } from '../api/drivers'
import type { Driver } from '../types'

/** The Drivers page's list, with its state in the URL. Active drivers, unless the URL says archived. */
export function useDrivers() {
  return useTable<Driver, 'search' | 'status' | 'licenceStatus'>({
    defaultSort: 'name',
    filters: ['search', 'status', 'licenceStatus'],
    load: async ({ page, pageSize, sort, filters }) => {
      const list = await listDrivers({
        page,
        pageSize,
        sort,
        search: filters.search,
        status: filters.status,
        licenceStatus: filters.licenceStatus,
      })
      // The contract types integers as number or string (.NET's number handling); the API sends numbers.
      return { items: list.items, total: Number(list.total) }
    },
  })
}
