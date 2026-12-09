import { http, HttpResponse, type PathParams } from 'msw'

import type {
  Organisation,
  OrganisationList,
  OrganisationStatus,
  OrganisationSummary,
} from '@/modules/organisations/types'
import { organisationSortFields, organisationStatuses } from '@/modules/organisations/types'
import type { ApiSchema } from '@/shared/api/types'

// Sample organisations for the Super Admin's screens (SPEC 7.2), used in mock mode and, while the
// endpoints are on the live mock list, on the live site (SPEC 6.3). Kept in memory, so changes are lost on
// reload. This file must not import src/mocks/auth: it may be in the live build (mocks/live/handlers.ts).

const names: [string, string, OrganisationStatus][] = [
  ['Kauri Freight', 'NZ', 'active'],
  ['Harbour Rentals', 'NZ', 'active'],
  ['Southern Cross Haulage', 'AU-NSW', 'active'],
  ['Tasman Plant Hire', 'NZ', 'trial'],
  ['Pohutukawa Couriers', 'NZ', 'active'],
  ['Blue Mountains Coaches', 'AU-NSW', 'suspended'],
  ['Rangitoto Logistics', 'NZ', 'active'],
  ['Hunter Valley Earthmoving', 'AU-NSW', 'trial'],
  ['Matariki Movers', 'NZ', 'cancelled'],
  ['Waitematā Waste', 'NZ', 'active'],
  ['Parramatta Removals', 'AU-NSW', 'active'],
  ['Kiwi Cold Chain', 'NZ', 'active'],
  ['Canterbury Cranes', 'NZ', 'suspended'],
  ['Illawarra Tankers', 'AU-NSW', 'active'],
  ['Otago Agri Services', 'NZ', 'trial'],
  ['Newcastle Fleet Leasing', 'AU-NSW', 'active'],
  ['Bay of Plenty Buses', 'NZ', 'active'],
  ['Central Coast Plumbing', 'AU-NSW', 'cancelled'],
  ['Waikato Builders Supply', 'NZ', 'active'],
  ['Hawkesbury Landscaping', 'AU-NSW', 'active'],
  ['Northland Timber Cartage', 'NZ', 'trial'],
  ['Sydney Event Trucks', 'AU-NSW', 'active'],
  ['Wellington Electrical', 'NZ', 'active'],
]

// What the summary adds to the organisation: its users and subscription, kept beside it until the users
// and subscription mocks hold them.
interface MockOrganisation {
  organisation: Organisation
  activeUserCount: number
  userLimit: number
  subscriptionEndDate: string | null
}

const cities = {
  NZ: ['Auckland', 'Wellington', 'Christchurch', 'Hamilton', 'Tauranga', 'Dunedin'],
  'AU-NSW': ['Sydney', 'Newcastle', 'Wollongong', 'Parramatta', 'Penrith', 'Gosford'],
} as const

const contacts = ['Aroha Ngata', 'James Wilson', 'Mere Tane', 'Sophie Chen', 'Liam Patel']

function seed(): MockOrganisation[] {
  return names.map(([tradingName, jurisdictionCode, status], i) => {
    const userLimit = [5, 10, 25, 50][i % 4]!
    const nz = jurisdictionCode === 'NZ'
    const slug = tradingName.toLowerCase().replace(/[^a-z]+/g, '')
    const city = cities[jurisdictionCode as keyof typeof cities][i % 6]!
    const physicalAddress = {
      line1: `${((i * 17) % 300) + 1} ${nz ? 'Great South Road' : 'Parramatta Road'}`,
      line2: i % 5 === 0 ? 'Unit 4' : null,
      city,
      region: nz ? null : 'NSW',
      postcode: nz ? String(1010 + i * 37) : String(2000 + i * 11),
      country: nz ? 'NZ' : 'AU',
    }
    const phoneTail = String(1000 + i).slice(-4)
    return {
      organisation: {
        id: `00000000-0000-7000-9000-${String(i + 1).padStart(12, '0')}`,
        code: `FC-${String(i + 1).padStart(4, '0')}`,
        tradingName,
        legalName: `${tradingName} ${nz ? 'Limited' : 'Pty Ltd'}`,
        // Made-up numbers in the right shape; only New Zealand organisations have an NZBN.
        nzbn: nz ? `94290${String(10000000 + i * 7919).slice(0, 8)}` : null,
        gstNumber: i % 4 === 3 ? null : `${100 + i}-${200 + i * 3}-${300 + i * 7}`,
        jurisdictionCode,
        timeZone: nz ? 'Pacific/Auckland' : 'Australia/Sydney',
        currency: nz ? 'NZD' : 'AUD',
        status,
        internalNotes: i % 3 === 1 ? 'Asked about telematics in the first call.' : '',
        primaryContact: {
          name: contacts[i % 5]!,
          email: `contact@${slug}.example`,
          phone: i % 6 === 5 ? null : nz ? `+64 9 555 ${phoneTail}` : `+61 2 5550 ${phoneTail}`,
        },
        billingEmail: `accounts@${slug}.example`,
        physicalAddress,
        // Every other organisation has a separate postal address.
        postalAddress:
          i % 2 === 0
            ? null
            : { ...physicalAddress, line1: `PO Box ${1000 + i * 13}`, line2: null },
        rowVersion: 1,
      },
      // Never above the limit: an organisation cannot have more active users than its user limit
      // (FR-T2, FR-U3).
      activeUserCount: (i * 7) % (userLimit + 1),
      userLimit,
      // Every third has an open-ended subscription; the others end on a calendar date (YYYY-MM-DD).
      subscriptionEndDate: i % 3 === 0 ? null : `2027-${String((i % 12) + 1).padStart(2, '0')}-28`,
    }
  })
}

function summary(o: MockOrganisation): OrganisationSummary {
  const { id, code, tradingName, status, jurisdictionCode } = o.organisation
  return {
    id,
    code,
    tradingName,
    status,
    jurisdictionCode,
    activeUserCount: o.activeUserCount,
    userLimit: o.userLimit,
    subscriptionEndDate: o.subscriptionEndDate,
  }
}

let organisations = seed()

/** Resets the sample organisations (tests). */
export function resetMockOrganisations() {
  organisations = seed()
}

type ValidationProblemDetails = ApiSchema<'ValidationProblemDetails'>
type ProblemDetails = ApiSchema<'ProblemDetails'>

function notFound() {
  return HttpResponse.json<ProblemDetails>({ status: 404, title: 'Not Found' }, { status: 404 })
}

function badRequest(errors: Record<string, string[]>) {
  return HttpResponse.json<ValidationProblemDetails>(
    { status: 400, title: 'One or more validation errors occurred.', errors },
    { status: 400 },
  )
}

// Compares two values for a sort; a null subscription end date (does not end) sorts after every date.
function compare(a: string | null, b: string | null) {
  if (a === b) return 0
  if (a === null) return 1
  if (b === null) return -1
  return a.localeCompare(b)
}

export const organisationHandlers = [
  http.get<PathParams, never, OrganisationList | ValidationProblemDetails>(
    '/api/platform/organisations',
    ({ request }) => {
      const query = new URL(request.url).searchParams
      const page = Number(query.get('page') ?? '1')
      const pageSize = Number(query.get('pageSize') ?? '20')
      const search = (query.get('search') ?? '').trim().toLowerCase()
      const status = query.get('status')
      const sort = query.get('sort') ?? 'code'
      const field = sort.replace(/^-/, '')

      // The checks of docs/backend.md (paging) and SPEC 7.2 (sort fields, fixed lists).
      const errors: Record<string, string[]> = {}
      if (!Number.isInteger(page) || page < 1) errors.page = ['Page must be 1 or more.']
      if (!Number.isInteger(pageSize) || pageSize < 1 || pageSize > 100) {
        errors.pageSize = ['Page size must be 1 to 100.']
      }
      if (!(organisationSortFields as readonly string[]).includes(field)) {
        errors.sort = ['Sort by code, tradingName, status or subscriptionEndDate.']
      }
      if (status !== null && !(organisationStatuses as string[]).includes(status)) {
        errors.status = ['Unknown status.']
      }
      if (Object.keys(errors).length > 0) {
        return badRequest(errors)
      }

      const key = field as (typeof organisationSortFields)[number]
      const matching = organisations
        .map(summary)
        .filter(
          (o) =>
            !search ||
            o.code.toLowerCase().includes(search) ||
            o.tradingName.toLowerCase().includes(search),
        )
        .filter((o) => !status || o.status === status)
        .sort((a, b) => (sort.startsWith('-') ? -1 : 1) * compare(a[key], b[key]))

      return HttpResponse.json<OrganisationList>({
        items: matching.slice((page - 1) * pageSize, page * pageSize),
        total: matching.length,
        page,
        pageSize,
      })
    },
  ),

  http.get<{ organisationId: string }, never, Organisation | ProblemDetails>(
    '/api/platform/organisations/:organisationId',
    ({ params }) => {
      const found = organisations.find((o) => o.organisation.id === params.organisationId)
      return found ? HttpResponse.json(found.organisation) : notFound()
    },
  ),
]
