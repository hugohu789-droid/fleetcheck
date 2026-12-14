import { http, HttpResponse } from 'msw'

import { today } from '@/shared/utils/dates'

import type { DriverDetail, MyLicence, VehicleAssignment } from '../types'

// Answers shaped as the real API's (docs/frontend.md, Tests), from a few drivers kept in memory, so the pages can be
// driven end to end. Not a mock-mode handler: screens built against the real API have none.

export const id = (n: number) => `00000000-0000-7000-8000-${String(n).padStart(12, '0')}`

export function assignment(
  n: number,
  driver: { id: string; name: string },
  plate: string,
  startDate: string,
  endDate: string | null = null,
): VehicleAssignment {
  return {
    id: id(n),
    vehicle: { id: id(500), plate },
    driver: { licenceExpired: false, ...driver },
    startDate,
    endDate,
    assignedBy: { id: id(100), displayName: 'Olivia Admin' },
    // 9:05:07 am and 4:30:45 pm in Auckland.
    assignedAt: '2026-11-02T20:05:07Z',
    endedBy: endDate ? { id: id(101), displayName: 'Oscar User' } : null,
    endedAt: endDate ? '2026-11-30T03:30:45Z' : null,
  }
}

/** The status is the API's to say; a test that needs another one gives it. */
export const licence = (expiresOn: string | null, status = expiresOn ? 'ok' : 'none') => ({
  expiresOn,
  status,
})

function seed(): DriverDetail[] {
  const mia = { id: id(1), name: 'Mia Tane' }
  const rest = {
    status: 'active',
    user: null,
    currentVehicleCount: 0,
    licence: null,
    rowVersion: 3,
  }
  return [
    {
      ...rest,
      ...mia,
      user: { id: id(101), displayName: 'Oscar User' },
      currentVehicleCount: 1,
      assignments: [
        assignment(201, mia, 'KFT101', '2026-11-03'),
        assignment(202, mia, 'KFT202', '2026-08-01', '2026-10-31'),
      ],
    },
    { ...rest, id: id(2), name: 'Jack Wilson', assignments: [] },
    { ...rest, id: id(3), name: 'Dana Former', status: 'archived', assignments: [] },
  ]
}

export const api = {
  drivers: seed(),
  sent: [] as { method: string; path: string; body: Record<string, unknown> }[],
  queries: [] as Record<string, string>[],
  /** What GET /api/vehicles/{id}/assignments answers, and how often it was asked. */
  vehicleAssignments: [] as VehicleAssignment[],
  /** The signed-in user's own licence; null for a user with no driver. */
  myLicence: null as MyLicence | null,
  historyReads: 0,
  /** An answer for a write to this path instead of the fake's own. */
  replies: new Map<string, Response>(),
  /** A write is answered once this is done: for what a form shows while saving. */
  hold: undefined as Promise<void> | undefined,
}

export function resetApi() {
  Object.assign(api, {
    drivers: seed(),
    sent: [],
    queries: [],
    vehicleAssignments: [],
    myLicence: null,
    historyReads: 0,
    replies: new Map(),
    hold: undefined,
  })
}

const page = <T>(items: T[]) =>
  HttpResponse.json({ items, total: items.length, page: 1, pageSize: 20 })

const missing = () => HttpResponse.json({ status: 404, title: 'Not found' }, { status: 404 })

export const problem = (status: number, body: Record<string, unknown> = {}) =>
  HttpResponse.json({ status, title: 'Refused', ...body }, { status })

function change(driverId: unknown, fields: Partial<DriverDetail>) {
  const index = api.drivers.findIndex((d) => d.id === driverId)
  const before = api.drivers[index]!
  api.drivers[index] = { ...before, ...fields, rowVersion: Number(before.rowVersion) + 1 }
  return HttpResponse.json(api.drivers[index])
}

/** Keeps the write, and gives the answer set for it, if any. `path` is without /api. */
async function record(request: Request) {
  const path = new URL(request.url).pathname.replace('/api', '')
  const body = (await request.json()) as Record<string, unknown>
  api.sent.push({ method: request.method, path, body })
  const reply = api.replies.get(path)
  api.replies.delete(path)
  await api.hold
  return { body, reply }
}

export const driverHandlers = [
  http.get('/api/drivers', ({ request }) => {
    const query = Object.fromEntries(new URL(request.url).searchParams)
    api.queries.push(query)
    const direction = query.sort?.startsWith('-') ? -1 : 1
    return page(
      api.drivers
        .filter((d) => d.status === (query.status ?? 'active'))
        .filter((d) => d.name.toLowerCase().includes((query.search ?? '').toLowerCase()))
        .sort((a, b) => a.name.localeCompare(b.name) * direction),
    )
  }),
  http.get('/api/drivers/:id', ({ params }) => {
    const found = api.drivers.find((d) => d.id === params.id)
    return found ? HttpResponse.json(found) : missing()
  }),
  http.post('/api/drivers', async ({ request }) => {
    const { body, reply } = await record(request)
    if (reply) return reply
    const created: DriverDetail = {
      id: id(9),
      name: String(body.name),
      status: 'active',
      user: null,
      currentVehicleCount: 0,
      licence: null,
      rowVersion: 1,
      assignments: [],
    }
    api.drivers.push(created)
    return HttpResponse.json(created, { status: 201 })
  }),
  http.put('/api/drivers/:id', async ({ request, params }) => {
    const { body, reply } = await record(request)
    return reply ?? change(params.id, { name: String(body.name) })
  }),
  http.put('/api/drivers/:id/user', async ({ request, params }) => {
    const { body, reply } = await record(request)
    const user = body.userId ? { id: String(body.userId), displayName: 'Linked User' } : null
    return reply ?? change(params.id, { user })
  }),
  http.put('/api/drivers/:id/licence', async ({ request, params }) => {
    const { body, reply } = await record(request)
    return reply ?? change(params.id, { licence: licence(body.expiresOn as string | null) })
  }),
  http.get('/api/auth/me/licence', () =>
    api.myLicence ? HttpResponse.json(api.myLicence) : missing(),
  ),
  http.put('/api/auth/me/licence', async ({ request }) => {
    const { body, reply } = await record(request)
    if (reply) return reply
    api.myLicence = { ...licence(body.expiresOn as string | null), rowVersion: 5 }
    return HttpResponse.json(api.myLicence)
  }),
  http.post('/api/drivers/:id/:action', async ({ request, params }) => {
    const { reply } = await record(request)
    return (
      reply ?? change(params.id, { status: params.action === 'archive' ? 'archived' : 'active' })
    )
  }),
  http.post('/api/vehicle-assignments', async ({ request }) => {
    const { body, reply } = await record(request)
    if (reply) return reply
    const driver = api.drivers.find((d) => d.id === body.driverId)!
    const created = assignment(
      209,
      { id: driver.id, name: driver.name },
      'KFT303',
      String(body.startDate ?? today()),
    )
    driver.assignments = [created, ...driver.assignments]
    api.vehicleAssignments = [created, ...api.vehicleAssignments]
    return HttpResponse.json(created, { status: 201 })
  }),
  http.post('/api/vehicle-assignments/:id/end', async ({ request, params }) => {
    const { body, reply } = await record(request)
    if (reply) return reply
    const all = [...api.drivers.flatMap((d) => d.assignments), ...api.vehicleAssignments]
    const ended = all.filter((a) => a.id === params.id)
    for (const a of ended) a.endDate = String(body.endDate ?? today())
    return HttpResponse.json(ended[0])
  }),
  http.post('/api/vehicle-assignments/:id/return', async ({ request }) => {
    const { reply } = await record(request)
    return reply ?? new HttpResponse(null, { status: 204 })
  }),
  http.get('/api/vehicles/:id/assignments', () => {
    api.historyReads++
    return HttpResponse.json(api.vehicleAssignments)
  }),
  http.get('/api/vehicles', () =>
    page([{ id: id(503), plate: 'KFT303', make: 'Isuzu', model: 'FVR' }]),
  ),
  http.get('/api/users', () =>
    page([{ id: id(102), displayName: 'Sam Lee', email: 'sam@kauri.example' }]),
  ),
]
