// Hand-written from the SPEC 7.2 contract (Organisations) because the endpoints are not built yet
// (mock first, SPEC 6.3; docs/frontend.md). The Organisation management API task deletes them and uses
// the generated types.

// Temporary: replace with the generated type when GET /api/platform/organisations is built (SPEC 7.2).
export type OrganisationStatus = 'trial' | 'active' | 'suspended' | 'cancelled'

// Temporary: replace with the generated type when GET /api/platform/organisations is built (SPEC 7.2).
export interface OrganisationSummary {
  id: string
  code: string
  tradingName: string
  status: OrganisationStatus
  jurisdictionCode: string
  activeUserCount: number
  userLimit: number
  /** Null when the subscription does not end. */
  subscriptionEndDate: string | null
}

// Temporary: replace with the generated type when GET /api/platform/organisations is built (SPEC 7.2).
export interface OrganisationListQuery {
  page: number
  pageSize: number
  search?: string
  status?: OrganisationStatus
  /** `code`, `tradingName`, `status` or `subscriptionEndDate`, with `-` for descending. */
  sort?: string
}

// Temporary: replace with the generated type when GET /api/platform/organisations is built (SPEC 7.2).
export interface OrganisationList {
  items: OrganisationSummary[]
  total: number
  page: number
  pageSize: number
}

export const organisationStatuses: OrganisationStatus[] = [
  'trial',
  'active',
  'suspended',
  'cancelled',
]

export const organisationSortFields = [
  'code',
  'tradingName',
  'status',
  'subscriptionEndDate',
] as const
