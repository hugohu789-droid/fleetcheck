import { http } from '@/shared/api/http'

import type {
  ChangeOrganisationStatusRequest,
  CreatedOrganisation,
  CreateOrganisationRequest,
  Organisation,
  OrganisationList,
  OrganisationListQuery,
  UpdateOrganisationRequest,
} from '../types'

const base = '/api/platform/organisations'
const one = (id: string) => `${base}/${encodeURIComponent(id)}`

/** The Super Admin's list of organisations (FR-T1). */
export async function listOrganisations(query: OrganisationListQuery): Promise<OrganisationList> {
  const { data } = await http.get<OrganisationList>(base, { params: query })
  return data
}

/** One organisation, for the Super Admin (FR-T1). */
export async function getOrganisation(organisationId: string): Promise<Organisation> {
  const { data } = await http.get<Organisation>(one(organisationId))
  return data
}

/** A new organisation in trial and its first Org Admin, with the temporary password shown once (FR-T5). */
export async function createOrganisation(
  request: CreateOrganisationRequest,
): Promise<CreatedOrganisation> {
  const { data } = await http.post<CreatedOrganisation>(base, request)
  return data
}

/** Edits the organisation's fields, with the version read (409 when it changed since). */
export async function updateOrganisation(
  organisationId: string,
  request: UpdateOrganisationRequest,
): Promise<Organisation> {
  const { data } = await http.put<Organisation>(one(organisationId), request)
  return data
}

/** Sets the status; suspending or cancelling ends its users' sessions (FR-T1). */
export async function changeOrganisationStatus(
  organisationId: string,
  request: ChangeOrganisationStatusRequest,
): Promise<Organisation> {
  const { data } = await http.post<Organisation>(`${one(organisationId)}/status`, request)
  return data
}
