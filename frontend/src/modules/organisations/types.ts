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

// Temporary: replace with the generated type when GET /api/platform/organisations/{organisationId} is
// built (SPEC 7.2).
export interface Address {
  line1: string
  line2: string | null
  city: string
  region: string | null
  postcode: string
  country: string
}

// Temporary: replace with the generated type when GET /api/platform/organisations/{organisationId} is
// built (SPEC 7.2).
export interface Contact {
  name: string
  email: string
  phone: string | null
}

// Temporary: replace with the generated type when GET /api/platform/organisations/{organisationId} is
// built (SPEC 7.2).
export interface Organisation {
  id: string
  code: string
  tradingName: string
  legalName: string
  /** Null, or 13 digits. */
  nzbn: string | null
  gstNumber: string | null
  /** A country or state of the jurisdiction tree (FR-J1), such as `NZ` or `AU-NSW`. */
  jurisdictionCode: string
  /** An IANA name, such as `Pacific/Auckland`. */
  timeZone: string
  /** ISO 4217, such as `NZD`. */
  currency: string
  status: OrganisationStatus
  internalNotes: string
  primaryContact: Contact
  billingEmail: string
  physicalAddress: Address
  /** Null when the postal address is the physical one. */
  postalAddress: Address | null
  rowVersion: number
}
