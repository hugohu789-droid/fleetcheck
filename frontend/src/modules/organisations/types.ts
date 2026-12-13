import type { ApiSchema } from '@/shared/api/types'

/** The organisation types come from the API contract (docs/frontend.md); the code unions narrow its strings. */
export type OrganisationSummary = ApiSchema<'OrganisationSummaryResponse'>
export type Organisation = ApiSchema<'OrganisationResponse'>
export type OrganisationList = ApiSchema<'PagedResponseOfOrganisationSummaryResponse'>
export type Address = ApiSchema<'AddressResponse'>
export type CreatedOrganisation = ApiSchema<'CreatedOrganisationResponse'>
export type CreateOrganisationRequest = ApiSchema<'CreateOrganisationRequest'>
export type UpdateOrganisationRequest = ApiSchema<'UpdateOrganisationRequest'>
export type ChangeOrganisationStatusRequest = ApiSchema<'ChangeOrganisationStatusRequest'>

export const organisationStatuses = ['trial', 'active', 'suspended', 'cancelled'] as const
export type OrganisationStatus = (typeof organisationStatuses)[number]

export interface OrganisationListQuery {
  page: number
  pageSize: number
  search?: string
  status?: OrganisationStatus
  /** `code`, `tradingName`, `status` or `subscriptionEndDate`, with `-` for descending. */
  sort?: string
}

/**
 * The choices of the demo release (specs/organisations-and-subscriptions.md, Organisations). Choosing a
 * jurisdiction fills in its time zone and currency, which can still be changed.
 */
export const jurisdictions = ['NZ', 'AU-NSW'] as const
export const timeZones = ['Pacific/Auckland', 'Pacific/Chatham', 'Australia/Sydney'] as const
export const currencies = ['NZD', 'AUD'] as const
export const countries = ['NZ', 'AU'] as const
export const jurisdictionDefaults: Record<
  (typeof jurisdictions)[number],
  { timeZone: string; currency: string; country: string }
> = {
  NZ: { timeZone: 'Pacific/Auckland', currency: 'NZD', country: 'NZ' },
  'AU-NSW': { timeZone: 'Australia/Sydney', currency: 'AUD', country: 'AU' },
}

/** The API's lengths (OrganisationRules). */
export const limits = {
  name: 200,
  nzbn: 13,
  gstNumber: 20,
  internalNotes: 2000,
  contactName: 200,
  email: 254,
  phone: 30,
  addressLine: 100,
  postcode: 10,
  reason: 500,
  fileSizeMb: 10,
} as const
