import { flushPromises, mount } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { createPinia } from 'pinia'
import { vi } from 'vitest'

import App from '@/App.vue'
import { appDirectives } from '@/app/directives'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockSuperAdmin } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { installAuth } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'
import { pageLoad } from '@/shared/testing/openApp'

import type { CreatedOrganisation, Organisation, OrganisationSummary } from '../types'

// Answers shaped as the real API's (docs/frontend.md, Tests), from a few organisations kept in memory, so
// the pages can be driven end to end. Not a mock-mode handler: screens built against the real API have none.

export const id = (n: number) => `00000000-0000-7000-9000-${String(n).padStart(12, '0')}`

export function organisation(overrides: Partial<Organisation> = {}): Organisation {
  return {
    id: id(1),
    code: 'FC-0001',
    tradingName: 'Kauri Freight',
    legalName: 'Kauri Freight Limited',
    nzbn: '9429041234567',
    gstNumber: '123-456-789',
    jurisdictionCode: 'NZ',
    timeZone: 'Pacific/Auckland',
    currency: 'NZD',
    status: 'active',
    internalNotes: null,
    primaryContact: { name: 'Aroha Ngata', email: 'aroha@kauri.example', phone: '021 555 0100' },
    billingEmail: 'accounts@kauri.example',
    physicalAddress: {
      line1: '12 Kauri Street',
      line2: null,
      city: 'Auckland',
      region: 'Auckland',
      postcode: '1010',
      country: 'NZ',
    },
    postalAddress: null,
    maxFileSizeMb: 1,
    rowVersion: 7,
    ...overrides,
  }
}

/** The organisations at the start of each test. */
export function seed(): Organisation[] {
  return [
    organisation(),
    organisation({
      id: id(2),
      code: 'FC-0002',
      tradingName: 'Harbour Rentals',
      legalName: 'Harbour Rentals Limited',
      internalNotes: 'Asked about telematics in the first call.',
      postalAddress: {
        line1: 'PO Box 4021',
        line2: null,
        city: 'Wellington',
        region: null,
        postcode: '6140',
        country: 'NZ',
      },
    }),
    organisation({
      id: id(3),
      code: 'FC-0003',
      tradingName: 'Southern Cross Haulage',
      jurisdictionCode: 'AU-NSW',
      timeZone: 'Australia/Sydney',
      currency: 'AUD',
      nzbn: null,
      gstNumber: null,
      primaryContact: { name: 'Sam Reid', email: 'sam@southerncross.example', phone: null },
      status: 'suspended',
    }),
    // Written before the organisation fields existed: only the name, code, time zone and status.
    organisation({
      id: id(4),
      code: 'FC-0004',
      tradingName: 'Blue Mountains Coaches',
      legalName: null,
      nzbn: null,
      gstNumber: null,
      jurisdictionCode: null,
      currency: null,
      primaryContact: null,
      billingEmail: null,
      physicalAddress: null,
      status: 'trial',
    }),
  ]
}

export type OrganisationUser = ApiSchema<'UserResponse'>

export function organisationUser(overrides: Partial<OrganisationUser> = {}): OrganisationUser {
  return {
    id: id(51),
    email: 'olivia@harbour.example',
    displayName: 'Olivia Admin',
    phone: null,
    jobTitle: null,
    status: 'active',
    roles: [{ id: id(201), code: 'org_admin', name: 'Organisation Admin' }],
    isShared: false,
    mustChangePassword: false,
    lastSignedInAt: '2026-12-11T20:30:00Z',
    disabledAt: null,
    rowVersion: 3,
    ...overrides,
  }
}

/** Each organisation's users by its ID; an organisation left out has none. */
const seedUsers = (): Record<string, OrganisationUser[]> => ({
  [id(2)]: [
    organisationUser(),
    organisationUser({
      id: id(52),
      email: 'dana@harbour.example',
      displayName: 'Dana Former',
      roles: [{ id: id(202), code: 'org_user', name: 'Organisation User' }],
      status: 'disabled',
      lastSignedInAt: null,
    }),
    organisationUser({
      id: id(53),
      email: 'shared@demo.fleetcheck.test',
      displayName: 'Shared Demo',
      isShared: true,
    }),
  ],
  [id(3)]: [organisationUser({ id: id(61), displayName: 'Sam Reid' })],
})

export interface FakeApi {
  organisations: Organisation[]
  users: Record<string, OrganisationUser[]>
  sent: { method: string; path: string; body: unknown }[]
  /** An answer for the next write instead of the fake's own, when set. */
  reply: Response | undefined
  /** When set, every write waits for it before answering: the page is seen while saving. */
  hold: Promise<void> | undefined
}

export const api: FakeApi = {
  organisations: seed(),
  users: seedUsers(),
  sent: [],
  reply: undefined,
  hold: undefined,
}

export function resetApi() {
  api.organisations = seed()
  api.users = seedUsers()
  api.sent = []
  api.reply = undefined
  api.hold = undefined
}

const summary = (o: Organisation): OrganisationSummary => ({
  id: o.id,
  code: o.code,
  tradingName: o.tradingName,
  status: o.status,
  jurisdictionCode: o.jurisdictionCode,
  activeUserCount: 2,
  userLimit: null,
  subscriptionEndDate: null,
})

async function record(request: Request, path: string) {
  api.sent.push({ method: request.method, path, body: await request.json() })
  await api.hold
  const reply = api.reply
  api.reply = undefined
  return reply
}

const notFound = () => HttpResponse.json({ status: 404, title: 'Not found' }, { status: 404 })

export const organisationHandlers = [
  http.get('/api/platform/organisations', ({ request }) => {
    const url = new URL(request.url)
    const search = url.searchParams.get('search')?.toLowerCase()
    const status = url.searchParams.get('status')
    const sort = url.searchParams.get('sort') ?? 'code'
    const field = sort.replace(/^-/, '') === 'tradingName' ? 'tradingName' : 'code'
    const rows = api.organisations
      .filter((o) => !status || o.status === status)
      .filter(
        (o) =>
          !search ||
          o.code.toLowerCase().includes(search) ||
          o.tradingName.toLowerCase().includes(search),
      )
      .sort((a, b) => a[field].localeCompare(b[field]) * (sort.startsWith('-') ? -1 : 1))
    return HttpResponse.json({
      items: rows.map(summary),
      total: rows.length,
      page: 1,
      pageSize: 20,
    })
  }),
  http.get('/api/platform/organisations/:id', ({ params }) => {
    const found = api.organisations.find((o) => o.id === params.id)
    return found ? HttpResponse.json(found) : notFound()
  }),
  http.post('/api/platform/organisations', async ({ request }) => {
    const answer = await record(request, 'create')
    if (answer) return answer
    const body = api.sent[api.sent.length - 1]!.body as Record<string, unknown>
    const { firstAdmin, ...fields } = body as { firstAdmin: { email: string; displayName: string } }
    const created = organisation({
      ...(fields as Partial<Organisation>),
      id: id(9),
      code: 'FC-0009',
      status: 'trial',
      rowVersion: 1,
    })
    api.organisations.push(created)
    const answerBody: CreatedOrganisation = {
      organisation: created,
      firstAdmin: { id: id(99), ...firstAdmin, temporaryPassword: 'Tmp7pass9word2Kx' },
    }
    return HttpResponse.json(answerBody, { status: 201 })
  }),
  http.put('/api/platform/organisations/:id', async ({ request, params }) => {
    const answer = await record(request, 'edit')
    if (answer) return answer
    const index = api.organisations.findIndex((o) => o.id === params.id)
    const body = api.sent[api.sent.length - 1]!.body as Partial<Organisation>
    api.organisations[index] = {
      ...api.organisations[index]!,
      ...body,
      rowVersion: Number(body.rowVersion) + 1,
    }
    return HttpResponse.json(api.organisations[index])
  }),
  http.post('/api/platform/organisations/:id/status', async ({ request, params }) => {
    const answer = await record(request, 'status')
    if (answer) return answer
    const index = api.organisations.findIndex((o) => o.id === params.id)
    const body = api.sent[api.sent.length - 1]!.body as { status: string; rowVersion: number }
    api.organisations[index] = {
      ...api.organisations[index]!,
      status: body.status,
      rowVersion: body.rowVersion + 1,
    }
    return HttpResponse.json(api.organisations[index])
  }),
  http.get('/api/platform/organisations/:id/users', ({ params }) => {
    const items = api.users[params.id as string] ?? []
    return HttpResponse.json({ items, total: items.length, page: 1, pageSize: 20 })
  }),
  http.get('/api/platform/organisations/:id/users/:userId', ({ params }) => {
    const found = api.users[params.id as string]?.find((u) => u.id === params.userId)
    return found ? HttpResponse.json(found) : notFound()
  }),
  http.post('/api/platform/organisations/:id/users', async ({ request, params }) => {
    const answer = await record(request, 'add-admin')
    if (answer) return answer
    const body = api.sent[api.sent.length - 1]!.body as Partial<OrganisationUser>
    const user = organisationUser({ ...body, id: id(59), mustChangePassword: true })
    ;(api.users[params.id as string] ??= []).push(user)
    return HttpResponse.json({ user, temporaryPassword: 'Tmp7pass9word2Kx' }, { status: 201 })
  }),
  http.post(
    '/api/platform/organisations/:id/users/:userId/:action',
    async ({ request, params }) => {
      const answer = await record(request, `${params.userId as string}/${params.action as string}`)
      if (answer) return answer
      const users = api.users[params.id as string] ?? []
      const index = users.findIndex((u) => u.id === params.userId)
      if (index < 0) return notFound()
      const status = { disable: 'disabled', enable: 'active' }[params.action as string]
      const changed = { ...users[index]!, rowVersion: Number(users[index]!.rowVersion) + 1 }
      if (status) changed.status = status
      users[index] = changed
      return HttpResponse.json(
        status ? changed : { user: changed, temporaryPassword: 'New4temp8pass6Wq' },
      )
    },
  ),
]

/** The app at `path`, signed in as the Super Admin, once the page has loaded (or failed). */
export async function openAsSuperAdmin(path: string, filesEnabled = false) {
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  auth.user = { ...mockSuperAdmin, isDemo: false, filesEnabled }
  auth.accessToken = `mock-access-token:${mockSuperAdmin.email}`
  installAuth({
    accessToken: () => auth.accessToken,
    refresh: () => auth.refresh(),
    sessionEnded: () => auth.clear(),
  })
  const router = createAppRouter()
  await router.push(path)
  await router.isReady()
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, createAppI18n(), appDirectives(pinia)] },
    attachTo: document.body,
  })
  await vi.waitFor(() => {
    const done = wrapper.find(
      '[data-test="organisation-detail"], [data-test="empty-state"], [data-test="page-error"], [data-test="data-table"], [data-test="data-cards"]',
    )
    if (!done.exists()) throw new Error('not loaded')
  }, pageLoad)
  await flushPromises()
  return { wrapper, router }
}
