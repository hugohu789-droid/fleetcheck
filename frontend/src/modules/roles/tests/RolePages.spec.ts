import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'

import { mockDemoAccounts, mockUser } from '@/mocks/auth'
import { handlers } from '@/mocks/handlers'
import { useAuthStore } from '@/modules/auth'
import { uninstallAuth } from '@/shared/api/http'
import { openAppAs } from '@/shared/testing/openApp'

import type { Role } from '../types'

import { catalogue, role, roleId, seedRoles, template } from './roleFixtures'

// The Roles screens (specs/roles-and-permissions.md, 3.5) against answers shaped as the real API's.

let roles: Role[] = []
let sent: { path: string; body: unknown }[] = []
/** An answer for the next write instead of the fake's own, when set. */
let reply: Response | undefined

async function record(request: Request) {
  sent.push({
    path: `${request.method} ${new URL(request.url).pathname}`,
    body: await request.json(),
  })
  const answer = reply
  reply = undefined
  return answer
}
const body = () => sent[sent.length - 1]!.body as Partial<Role>
function change(id: string, fields: Partial<Role>) {
  const index = roles.findIndex((r) => r.id === id)
  const before = roles[index]!
  roles[index] = { ...before, ...fields, rowVersion: Number(before.rowVersion) + 1 }
  return HttpResponse.json(roles[index])
}

const server = setupServer(
  ...handlers,
  http.get('/api/permissions', () => HttpResponse.json(catalogue)),
  http.get('/api/roles', () => HttpResponse.json(roles)),
  http.get('/api/roles/:id', ({ params }) => {
    const found = roles.find((r) => r.id === params.id)
    return found ? HttpResponse.json(found) : HttpResponse.json({ status: 404 }, { status: 404 })
  }),
  http.post('/api/roles', async ({ request }) => {
    const answer = await record(request)
    if (answer) return answer
    const created = role({ ...body(), id: roleId(8), rowVersion: 1 })
    roles.push(created)
    return HttpResponse.json(created, { status: 201 })
  }),
  http.put('/api/roles/:id', async ({ request, params }) => {
    const answer = await record(request)
    const { name, vehicleScope, permissions } = body()
    return answer ?? change(params.id as string, { name, vehicleScope, permissions })
  }),
  http.post('/api/roles/:id/:action', async ({ request, params }) => {
    const answer = await record(request)
    const status = params.action === 'disable' ? 'disabled' : 'active'
    return answer ?? change(params.id as string, { status })
  }),
  http.get('/api/platform/role-templates', () => HttpResponse.json([template()])),
  http.get('/api/platform/role-templates/:id', () => HttpResponse.json(template())),
  http.put('/api/platform/role-templates/:id', async ({ request }) => {
    const answer = await record(request)
    const { name, permissions } = body()
    return answer ?? HttpResponse.json(template({ name, permissions, rowVersion: 8 }))
  }),
)

const mounted: { unmount(): void }[] = []
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => {
  roles = seedRoles()
  sent = []
  reply = undefined
})
afterEach(() => {
  mounted.splice(0).forEach((wrapper) => wrapper.unmount())
  server.resetHandlers()
  uninstallAuth()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

async function open(path: string, loaded: string, as = 'Organisation Admin') {
  const opened = await openAppAs(as, path, loaded)
  mounted.push(opened.wrapper)
  return opened
}
type Wrapper = Awaited<ReturnType<typeof open>>['wrapper']
const box = (wrapper: Wrapper, name: string) => wrapper.find(`[data-test="${name}"]`)
const ticked = (wrapper: Wrapper) =>
  wrapper
    .findAll('[data-test^="permission-"]')
    .filter((b) => b.attributes('aria-checked') === 'true')
    .map((b) => b.attributes('data-test')!.slice('permission-'.length))
    .filter((name) => name !== 'tree')
const isDisabled = (wrapper: Wrapper, name: string) =>
  box(wrapper, name).classes().includes('n-checkbox--disabled')
async function save(wrapper: Wrapper) {
  await box(wrapper, 'role-form').trigger('submit')
  await flushPromises()
}
const problem = (status: number, rest: Record<string, unknown>) =>
  HttpResponse.json({ status, title: 'Refused', ...rest }, { status })

describe('the roles list', () => {
  it("shows the organisation's roles, and opens a copy as a new role", async () => {
    const { wrapper, router } = await open('/roles', '[data-test="role-row"]')
    const rows = wrapper.findAll('[data-test="role-row"]').map((r) => r.text())
    expect(rows[0]).toContain('Organisation Admin')
    expect(rows[0]).toContain('Built-in')
    expect(rows[0]).toContain('2 active users')
    expect(rows[2]).not.toContain('Built-in')
    expect(rows[2]).toContain('No active users')

    await box(wrapper, 'copy-org_admin').trigger('click')
    // The first test to open the editor waits for its import, over a second on a busy machine.
    await vi.waitFor(() => expect(box(wrapper, 'role-form').exists()).toBe(true), { timeout: 5000 })

    expect(router.currentRoute.value.fullPath).toBe(`/roles/new?from=${roleId(1)}`)
    expect(wrapper.text()).toContain('Copy of Organisation Admin')
    // Not the two permissions only the Organisation Admin role may have.
    expect(ticked(wrapper)).toEqual(['vehicle:read', 'user:read', 'role:read'])
  })

  it('offers no writes without role:write', async () => {
    const { wrapper, router } = await open('/roles', '[data-test="role-row"]')
    const reader = { ...mockUser(mockDemoAccounts[0]!), permissions: ['role:read'] }
    useAuthStore(wrapper.vm.$pinia).user = reader
    await flushPromises()
    expect(box(wrapper, 'add-role').exists()).toBe(false)
    expect(box(wrapper, 'copy-org_admin').exists()).toBe(false)

    await router.push(`/roles/${roleId(3)}`)
    await vi.waitFor(() => expect(box(wrapper, 'role-form').exists()).toBe(true))
    expect(box(wrapper, 'save-role').exists()).toBe(false)
    expect(box(wrapper, 'toggle-status').exists()).toBe(false)
    expect(isDisabled(wrapper, 'permission-vehicle:read')).toBe(true)
  })
})

describe('a role that loses role:read while a role is open', () => {
  it('does not get the template editor or the template list', async () => {
    const { wrapper, router } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    const auth = useAuthStore(wrapper.vm.$pinia)
    auth.user = { ...auth.user!, permissions: ['vehicle:read'] }
    await flushPromises()
    expect(box(wrapper, 'save-role').exists()).toBe(false)
    expect(isDisabled(wrapper, 'permission-vehicle:read')).toBe(true)

    // This app has no route guard (app/tests/guard.spec.ts), so it shows which of the two lists the page picks.
    let templateReads = 0
    server.use(
      http.get('/api/platform/role-templates', () => {
        templateReads++
        return HttpResponse.json([template()])
      }),
    )
    await router.push('/roles')
    await vi.waitFor(() => expect(box(wrapper, 'role-row').exists()).toBe(true))
    expect(templateReads).toBe(0)
  })
})

describe('the role editor', () => {
  it('makes a role, ticking the view a function needs, and opens it', async () => {
    const { wrapper, router } = await open('/roles/new', '[data-test="role-form"]')
    await save(wrapper)
    expect(wrapper.text()).toContain('Required.')
    expect(wrapper.text()).toContain('Give the role at least one permission.')
    expect(sent).toHaveLength(0)

    await wrapper.find('[data-test="role-name"] input').setValue('  Mechanics ')
    await box(wrapper, 'permission-vehicle_record:write').trigger('click')
    await save(wrapper)

    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(`/roles/${roleId(8)}`))
    expect(sent).toEqual([
      {
        path: 'POST /api/roles',
        body: {
          name: 'Mechanics',
          vehicleScope: 'all',
          permissions: ['vehicle_record:write', 'vehicle:read'],
        },
      },
    ])
  })

  it('saves the name and permissions with the version, and says when people get them', async () => {
    const { wrapper } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    await box(wrapper, 'permission-vehicle:read').trigger('click')
    expect(ticked(wrapper)).toEqual([])
    await box(wrapper, 'menu-vehicles').trigger('click')
    expect(ticked(wrapper)).toEqual(['vehicle:read', 'vehicle:write', 'vehicle_record:write'])
    await save(wrapper)

    await vi.waitFor(() =>
      expect(document.body.textContent).toContain(
        'People who are signed in get the change within 15 minutes.',
      ),
    )
    expect(sent[0]).toEqual({
      path: `PUT /api/roles/${roleId(3)}`,
      body: {
        name: 'Yard staff',
        vehicleScope: 'all',
        permissions: ['vehicle:read', 'vehicle:write', 'vehicle_record:write'],
        rowVersion: 5,
      },
    })
  })

  it('limits a role to assigned vehicles, unticking and locking what it may not hold', async () => {
    const { wrapper } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    const choose = (scope: string) =>
      wrapper.find(`[data-test="scope-${scope}"] input`).setValue(true)
    expect(ticked(wrapper)).toEqual(['vehicle:read', 'vehicle:write'])

    await choose('assigned')
    expect(ticked(wrapper)).toEqual(['vehicle:read'])
    expect(isDisabled(wrapper, 'permission-vehicle:write')).toBe(true)
    expect(wrapper.text()).toContain('Only for a role that covers all vehicles.')
    expect(wrapper.text()).toContain('the driver they are linked to')
    // The menu's own box ticks only what such a role may hold.
    await box(wrapper, 'menu-vehicles').trigger('click')
    expect(ticked(wrapper)).toEqual(['vehicle:read', 'vehicle_record:write'])
    await save(wrapper)
    await vi.waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]!.body).toEqual({
      name: 'Yard staff',
      vehicleScope: 'assigned',
      permissions: ['vehicle:read', 'vehicle_record:write'],
      rowVersion: 5,
    })

    await choose('all')
    expect(isDisabled(wrapper, 'permission-vehicle:write')).toBe(false)
  })

  it('copies a limited role as a limited one, and marks it in the list', async () => {
    roles[2] = { ...roles[2]!, vehicleScope: 'assigned', permissions: ['vehicle:read'] }
    const { wrapper } = await open('/roles', '[data-test="role-row"]')
    const rows = wrapper.findAll('[data-test="role-row"]').map((r) => r.text())
    expect(rows.map((r) => r.includes('Assigned vehicles only'))).toEqual([false, false, true])

    await box(wrapper, 'copy-custom_yard').trigger('click')
    await vi.waitFor(() => expect(box(wrapper, 'role-form').exists()).toBe(true))
    await wrapper.find('[data-test="role-name"] input').setValue('Couriers')
    await save(wrapper)
    await vi.waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]!.body).toMatchObject({ name: 'Couriers', vehicleScope: 'assigned' })
  })

  it("shows the API's refusal under the vehicles", async () => {
    reply = problem(400, { errors: { vehicleScope: ['Choose all or assigned.'] } })
    const { wrapper } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    await save(wrapper)
    await vi.waitFor(() => expect(wrapper.text()).toContain('Choose all or assigned.'))
    expect(box(wrapper, 'form-error').exists()).toBe(false)
  })

  it('locks what the Organisation Admin role keeps, and offers no disable', async () => {
    const { wrapper } = await open(`/roles/${roleId(1)}`, '[data-test="role-form"]')
    expect(isDisabled(wrapper, 'permission-user:write')).toBe(true)
    expect(isDisabled(wrapper, 'permission-vehicle:read')).toBe(false)
    expect(wrapper.text()).toContain('The Organisation Admin role always keeps this.')
    expect(wrapper.text()).toContain('The Organisation Admin role always covers all vehicles.')
    expect(wrapper.findAll('[data-test="vehicle-scope"] input:disabled')).toHaveLength(2)
    expect(box(wrapper, 'toggle-status').exists()).toBe(false)
  })

  it('is read-only for a built-in role of a shared organisation', async () => {
    roles[1] = { ...roles[1]!, isLocked: true }
    const { wrapper } = await open(`/roles/${roleId(2)}`, '[data-test="role-form"]')
    expect(box(wrapper, 'role-locked').text()).toContain('shared test organisation')
    expect(box(wrapper, 'save-role').exists()).toBe(false)
    expect(box(wrapper, 'toggle-status').exists()).toBe(false)
  })

  it("shows the API's refusal under the name", async () => {
    reply = problem(400, { errors: { name: ['Another role has this name.'] } })
    const { wrapper } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    await save(wrapper)
    await vi.waitFor(() => expect(wrapper.text()).toContain('Another role has this name.'))
    expect(box(wrapper, 'form-error').exists()).toBe(false)
  })

  it('reads a role changed by someone else again, and saves that with the new version', async () => {
    const { wrapper } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    await wrapper.find('[data-test="role-name"] input').setValue('Typed over the old copy')
    roles[2] = { ...roles[2]!, name: 'Yard team', rowVersion: 9 }
    reply = problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    await save(wrapper)
    const input = () => wrapper.find('[data-test="role-name"] input').element as HTMLInputElement
    await vi.waitFor(() => expect(input().value).toBe('Yard team'))
    expect(box(wrapper, 'form-error').text()).toContain('Someone else changed this role')

    await save(wrapper)
    await vi.waitFor(() => expect(sent).toHaveLength(2))
    expect(sent[1]!.body).toMatchObject({ name: 'Yard team', rowVersion: 9 })
  })

  it('disables a role, or says that someone has it, and keeps what is typed', async () => {
    const { wrapper } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    await wrapper.find('[data-test="role-name"] input').setValue('Typed')
    reply = problem(409, { type: 'urn:fleetcheck:problem:role-in-use' })
    await box(wrapper, 'toggle-status').trigger('click')
    await vi.waitFor(() =>
      expect(box(wrapper, 'form-error').text()).toContain('Give them another role first'),
    )

    await box(wrapper, 'toggle-status').trigger('click')
    await vi.waitFor(() => expect(box(wrapper, 'toggle-status').text()).toBe('Enable'))
    expect(sent[1]).toEqual({
      path: `POST /api/roles/${roleId(3)}/disable`,
      body: { rowVersion: 5 },
    })
    expect((wrapper.find('[data-test="role-name"] input').element as HTMLInputElement).value).toBe(
      'Typed',
    )
  })

  it('asks before leaving with unsaved changes, and not once they are saved or undone', async () => {
    const { wrapper, router } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    const inBody = (name: string) =>
      document.body.querySelector<HTMLElement>(`[data-test="${name}"]`)
    const name = wrapper.find('[data-test="role-name"] input')
    // Opens the list by its link, waits for the question, and answers it.
    const leave = async (answer: string) => {
      await box(wrapper, 'back-to-list').trigger('click')
      await vi.waitFor(() => expect(inBody('unsaved-dialog')).not.toBeNull())
      inBody(answer)!.click()
      await flushPromises()
    }
    const unload = () => {
      const event = new Event('beforeunload', { cancelable: true })
      window.dispatchEvent(event)
      return event.defaultPrevented
    }
    expect(unload()).toBe(false)

    await name.setValue('Typed')
    expect(unload()).toBe(true)
    await leave('unsaved-stay')
    expect(router.currentRoute.value.path).toBe(`/roles/${roleId(3)}`)
    expect((name.element as HTMLInputElement).value).toBe('Typed')

    // A change of status saves nothing of what is typed.
    await box(wrapper, 'toggle-status').trigger('click')
    await vi.waitFor(() => expect(box(wrapper, 'toggle-status').text()).toBe('Enable'))
    expect(unload()).toBe(true)

    await save(wrapper)
    await vi.waitFor(() => expect(sent).toHaveLength(2))
    await vi.waitFor(() => expect(unload()).toBe(false))
    await name.setValue('Typed again')
    expect(unload()).toBe(true)
    await name.setValue('Typed')
    expect(unload()).toBe(false)

    await name.setValue('Lost')
    await leave('unsaved-leave')
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/roles'))
  })

  it('goes to the sign-in page without asking when the session has ended', async () => {
    const { wrapper, router } = await open(`/roles/${roleId(3)}`, '[data-test="role-form"]')
    await wrapper.find('[data-test="role-name"] input').setValue('Typed')
    useAuthStore(wrapper.vm.$pinia).clear()
    await router.push('/login')
    expect(router.currentRoute.value.path).toBe('/login')
  })

  it('says so when there is no such role', async () => {
    const { wrapper } = await open(`/roles/${roleId(77)}`, '[data-test="empty-state"]')
    expect(wrapper.text()).toContain('Role not found')
  })
})

describe('the Super Admin', () => {
  it('edits a template, told whom a change reaches', async () => {
    const { wrapper } = await open('/roles', '[data-test="role-row"]', 'Super Admin')
    expect(box(wrapper, 'templates-note').text()).toContain('only organisations created later')
    expect(box(wrapper, 'add-role').exists()).toBe(false)

    await wrapper.find('[data-test="role-row"] a').trigger('click')
    await vi.waitFor(() => expect(box(wrapper, 'role-form').exists()).toBe(true))
    await wrapper.find('[data-test="role-name"] input').setValue('Yard Manager')
    await save(wrapper)

    await vi.waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]).toEqual({
      path: `PUT /api/platform/role-templates/${roleId(9)}`,
      body: {
        name: 'Yard Manager',
        vehicleScope: 'all',
        permissions: ['vehicle:read'],
        rowVersion: 7,
      },
    })
    await vi.waitFor(() => expect(box(wrapper, 'page-title').text()).toBe('Yard Manager'))
  })
})
