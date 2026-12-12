import { useTable } from '@/shared/composables/useTable'

import { listVehicles } from '../api/vehicles'
import type { VehicleSummary } from '../types'

type Filter = 'search' | 'operationalStatus' | 'complianceStatus' | 'notRoadLegal' | 'assignedToMe'

/** The Vehicles page's list (specs/vehicles.md, Demo v1, part 1): search, filters, sort and paging in the URL. */
export function useVehicles() {
  return useTable<VehicleSummary, Filter>({
    defaultSort: 'plate',
    filters: ['search', 'operationalStatus', 'complianceStatus', 'notRoadLegal', 'assignedToMe'],
    load: async ({ page, pageSize, sort, filters }) => {
      const list = await listVehicles({
        page,
        pageSize,
        sort,
        search: filters.search,
        operationalStatus: filters.operationalStatus,
        complianceStatus: filters.complianceStatus,
        // Only `true` is a filter; anything else in the URL is left out.
        notRoadLegal: filters.notRoadLegal === 'true' ? true : undefined,
        assignedToMe: filters.assignedToMe === 'true' ? true : undefined,
      })
      // The contract types integers as number or string (.NET's number handling); the API sends numbers.
      return { items: list.items, total: Number(list.total) }
    },
  })
}
