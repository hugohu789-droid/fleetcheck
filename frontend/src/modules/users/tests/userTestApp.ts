import { flushPromises, mount } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { createPinia } from 'pinia'
import { vi } from 'vitest'

import App from '@/App.vue'
import { appDirectives } from '@/app/directives'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { installAuth } from '@/shared/api/http'
import { pageLoad } from '@/shared/testing/openApp'

import type { ApiSchema } from '@/shared/api/types'

import type { User } from '../types'
import type { Role } from '@/modules/roles'

// Answers shaped as the real API's (docs/frontend.md, Tests), from a few users kept in memory, so the page can be
// driven end to end. Not a mock-mode handler: screens built against the real API have none.

export const id = (n: number) => `00000000-0000-7000-8000-${String(n).padStart(12, '0')}`

/** The signed-in Org Admin: an organisation's own account, not a shared one. */
export const signedIn = { ...mockUser(mockDemoAccounts[0]!), id: id(1), isDemo: false }

/** The organisation's roles: three it started with, the last limited to assigned vehicles, and one it disabled. */
export const roles: Role[] = [
  ['org_admin', 'Organisation Admin', 'active'],
  ['org_user', 'Organisation User', 'active'],
  ['custom_old', 'Old role', 'disabled'],
  ['driver', 'Driver', 'active'],
].map(([code, name, status], i) => ({
  id: id(201 + i),
  code: code!,
  name: name!,
  templateCode: null,
  vehicleScope: code === 'driver' ? 'assigned' : 'all',
  status: status!,
  isProtected: i === 0,
  isLocked: false,
  activeUserCount: 1,
  permissions: [],
  rowVersion: 1,
}))

/** One of them as a user's answer names it. */
export const held = (index: number) => {
  const { id, code, name } = roles[index]!
  return { id, code, name }
}

export function user(overrides: Partial<User> = {}): User {
  return {
    id: id(1),
    email: 'olivia@kauri.example',
    displayName: 'Olivia Admin',
    phone: null,
    jobTitle: null,
    status: 'active',
    roles: [held(0)],
    isShared: false,
    mustChangePassword: false,
    lastSignedInAt: '2026-12-11T20:30:00Z',
    disabledAt: null,
    rowVersion: 3,
    ...overrides,
  }
}

/** The users at the start of each test. */
export function seed(): User[] {
  return [
    user(),
    user({
      id: id(2),
      email: 'oscar@kauri.example',
      displayName: 'Oscar Driver',
      phone: '021 555 0101',
      jobTitle: 'Driver',
      roles: [held(1)],
      lastSignedInAt: null,
    }),
    user({
      id: id(3),
      email: 'dana@kauri.example',
      displayName: 'Dana Former',
      status: 'disabled',
      roles: [held(1)],
      disabledAt: '2026-12-01T00:00:00Z',
    }),
    user({
      id: id(4),
      email: 'shared@demo.fleetcheck.test',
      displayName: 'Shared Demo',
      isShared: true,
    }),
  ]
}

export interface FakeApi {
  users: User[]
  sent: { method: string; path: string; body: unknown }[]
  /** An answer for the next write instead of the fake's own, when set. */
  reply: Response | undefined
}

export const api: FakeApi = { users: seed(), sent: [], reply: undefined }

export function resetApi() {
  api.users = seed()
  api.sent = []
  api.reply = undefined
}

async function record(request: Request, path: string) {
  api.sent.push({ method: request.method, path, body: await request.json() })
  const reply = api.reply
  api.reply = undefined
  return reply
}

function change(userId: string, fields: Partial<User>) {
  const index = api.users.findIndex((u) => u.id === userId)
  api.users[index] = {
    ...api.users[index]!,
    ...fields,
    rowVersion: Number(api.users[index]!.rowVersion) + 1,
  }
  return api.users[index]!
}

// What a write stores: the request's role IDs come back as the roles they name.
function stored(body: unknown): Partial<User> {
  const { roles: ids, ...fields } = body as Omit<Partial<User>, 'roles'> & { roles: string[] }
  return {
    ...fields,
    roles: roles.map((_, i) => held(i)).filter((r) => ids.includes(r.id)),
  }
}

export const userHandlers = [
  http.get('/api/roles', () => HttpResponse.json(roles)),
  http.get('/api/users', ({ request }) => {
    const url = new URL(request.url)
    const search = url.searchParams.get('search')?.toLowerCase()
    const status = url.searchParams.get('status')
    const role = url.searchParams.get('role')
    const sort = url.searchParams.get('sort') ?? 'displayName'
    const field = sort.replace(/^-/, '') === 'email' ? 'email' : 'displayName'
    const rows = api.users
      .filter((u) => !status || u.status === status)
      .filter((u) => !role || u.roles.some((r) => r.id === role))
      .filter(
        (u) =>
          !search ||
          u.email.toLowerCase().includes(search) ||
          u.displayName.toLowerCase().includes(search),
      )
      .sort((a, b) => a[field].localeCompare(b[field]) * (sort.startsWith('-') ? -1 : 1))
    return HttpResponse.json({ items: rows, total: rows.length, page: 1, pageSize: 20 })
  }),
  http.get('/api/users/:id', ({ params }) => {
    const found = api.users.find((u) => u.id === params.id)
    return found
      ? HttpResponse.json(found)
      : HttpResponse.json({ status: 404, title: 'Not found' }, { status: 404 })
  }),
  http.post('/api/users', async ({ request }) => {
    const answer = await record(request, 'create')
    if (answer) return answer
    const body = stored(api.sent[api.sent.length - 1]!.body)
    const created = user({
      ...body,
      id: id(9),
      mustChangePassword: true,
      lastSignedInAt: null,
      rowVersion: 1,
    })
    api.users.push(created)
    return HttpResponse.json(
      { user: created, temporaryPassword: 'Tmp7pass9word2Kx' },
      { status: 201 },
    )
  }),
  http.put('/api/users/:id', async ({ request, params }) => {
    const answer = await record(request, 'edit')
    if (answer) return answer
    const body = stored(api.sent[api.sent.length - 1]!.body)
    delete body.rowVersion
    return HttpResponse.json(change(params.id as string, body))
  }),
  http.post('/api/users/:id/:action', async ({ request, params }) => {
    const action = params.action as string
    const answer = await record(request, action)
    if (answer) return answer
    const userId = params.id as string
    if (action === 'reset-password') {
      const changed = change(userId, { mustChangePassword: true })
      return HttpResponse.json({ user: changed, temporaryPassword: 'New4temp8pass6Wq' })
    }
    return HttpResponse.json(
      change(
        userId,
        action === 'disable'
          ? { status: 'disabled', disabledAt: '2026-12-12T01:00:00Z' }
          : { status: 'active', disabledAt: null },
      ),
    )
  }),
]

/** The app at `path`, signed in as the given account (the Org Admin by default), once the page has loaded. */
export async function openUsers(
  path = '/users',
  account: ApiSchema<'SignedInUserResponse'> = signedIn,
) {
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  auth.user = account
  auth.accessToken = `mock-access-token:${account.email}`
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
      '[data-test="empty-state"], [data-test="page-error"], [data-test="data-table"], [data-test="data-cards"], [data-test="coming-soon"]',
    )
    if (!done.exists()) throw new Error('not loaded')
  }, pageLoad)
  await flushPromises()
  return { wrapper, router, auth }
}
