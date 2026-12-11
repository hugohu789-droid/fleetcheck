import { useTable } from '@/shared/composables/useTable'

import { listOrganisations } from '../api/organisations'
import type { OrganisationStatus, OrganisationSummary } from '../types'

/** The Super Admin's organisation list (FR-T1): search and status filters, sort and paging in the URL. */
export function useOrganisations() {
  return useTable<OrganisationSummary, 'search' | 'status'>({
    defaultSort: 'code',
    filters: ['search', 'status'],
    load: async ({ page, pageSize, sort, filters }) => {
      const list = await listOrganisations({
        page,
        pageSize,
        sort,
        search: filters.search,
        status: filters.status as OrganisationStatus | undefined,
      })
      // The contract types integers as number or string (.NET's number handling); the API sends numbers.
      return { items: list.items, total: Number(list.total) }
    },
  })
}
