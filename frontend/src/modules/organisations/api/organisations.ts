import { http } from '@/shared/api/http'

import type { OrganisationList, OrganisationListQuery } from '../types'

/** The Super Admin's list of organisations (SPEC 7.2, FR-T1). */
export async function listOrganisations(query: OrganisationListQuery): Promise<OrganisationList> {
  const { data } = await http.get<OrganisationList>('/api/platform/organisations', {
    params: query,
  })
  return data
}
