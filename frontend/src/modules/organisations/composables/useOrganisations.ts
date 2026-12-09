import { useTable } from '@/shared/composables/useTable'

import { listOrganisations } from '../api/organisations'
import type { OrganisationStatus, OrganisationSummary } from '../types'

/** The Super Admin's organisation list (SPEC 7.2): search and status filters, sort and paging in the URL. */
export function useOrganisations() {
  return useTable<OrganisationSummary, 'search' | 'status'>({
    defaultSort: 'code',
    filters: ['search', 'status'],
    load: ({ page, pageSize, sort, filters }) =>
      listOrganisations({
        page,
        pageSize,
        sort,
        search: filters.search,
        status: filters.status as OrganisationStatus | undefined,
      }),
  })
}
