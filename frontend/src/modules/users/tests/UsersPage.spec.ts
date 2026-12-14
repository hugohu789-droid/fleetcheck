import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NModal } from 'naive-ui'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { mockDemoAccounts, mockSuperAdmin, mockUser } from '@/mocks/auth'
import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia } from '@/shared/testing/matchMedia'

import UserPasswordDialog from '../components/UserPasswordDialog.vue'

import { api, held, id, openUsers, resetApi, roles, userHandlers } from './userTestApp'

// The Org Admin's users page (specs/users.md, FR-U1 to FR-U3) against answers shaped as the real API's.

const server = setupServer(...handlers, ...userHandlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  resetApi()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

type Wrapper = Awaited<ReturnType<typeof openUsers>>['wrapper']
const cellTexts = (wrapper: Wrapper, column: number) =>
  wrapper.findAll('tbody tr').map((row) => row.findAll('td')[column]?.text())

// Drawers and dialogs are teleported to the body.
const inBody = (selector: string) => {
  const element = document.body.querySelector(selector)
  if (!element) throw new Error(`no ${selector}`)
  return element as HTMLElement
}
const exists = (selector: string) => document.body.querySelector(selector) !== null

async function type(name: string, value: string) {
  const input = inBody(`[data-test="${name}"] input`) as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input'))
  input.dispatchEvent(new Event('blur'))
  await flushPromises()
}

async function click(selector: string) {
  inBody(selector).click()
  await flushPromises()
}

const problem = (status: number, body: Record<string, unknown> = {}) =>
  HttpResponse.json({ status, title: 'Refused', ...body }, { status })

describe('the users list (FR-U1)', () => {
  it('shows the users by name with roles, status and last sign-in', async () => {
    const { wrapper } = await openUsers()
    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Users')
    expect(cellTexts(wrapper, 0)).toEqual([
      'Dana Former',
      'Olivia Admin',
      'Oscar Driver',
      'Shared DemoShared',
    ])
    const oscar = wrapper
      .findAll('tbody tr')[2]!
      .findAll('td')
      .map((td) => td.text())
    expect(oscar.slice(0, 5)).toEqual([
      'Oscar Driver',
      'oscar@kauri.example',
      'Organisation User',
      'Active',
      'Never',
    ])
  })

  it('filters by status and role from the URL, and searches once typing pauses', async () => {
    const disabled = await openUsers('/users?status=disabled')
    expect(cellTexts(disabled.wrapper, 0)).toEqual(['Dana Former'])
    disabled.wrapper.unmount()
    document.body.innerHTML = ''
    uninstallAuth()

    const { wrapper, router } = await openUsers(`/users?role=${held(0).id}`)
    expect(cellTexts(wrapper, 0)).toEqual(['Olivia Admin', 'Shared DemoShared'])
    await wrapper.find('[data-test="user-search"] input').setValue('oli')
    await vi.waitFor(() =>
      expect(router.currentRoute.value.query).toEqual({ role: held(0).id, search: 'oli' }),
    )
    await vi.waitFor(() => expect(cellTexts(wrapper, 0)).toEqual(['Olivia Admin']))
  })

  it('sorts by email from the header button', async () => {
    const { wrapper, router } = await openUsers()
    await wrapper.find('thead [data-test="sort-email"]').trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ sort: 'email' }))
    await vi.waitFor(() => expect(cellTexts(wrapper, 1)[0]).toBe('dana@kauri.example'))
  })

  it('offers no change to a shared account, and no disable or reset on the own account', async () => {
    const { wrapper } = await openUsers()
    expect(wrapper.find(`[data-test="edit-user-${id(4)}"]`).exists()).toBe(false)
    expect(wrapper.find(`[data-test="reset-user-${id(4)}"]`).exists()).toBe(false)
    expect(wrapper.find(`[data-test="edit-user-${id(1)}"]`).exists()).toBe(true)
    expect(wrapper.find(`[data-test="disable-user-${id(1)}"]`).exists()).toBe(false)
    expect(wrapper.find(`[data-test="reset-user-${id(1)}"]`).exists()).toBe(false)
    expect(wrapper.find(`[data-test="disable-user-${id(2)}"]`).exists()).toBe(true)
    expect(wrapper.find(`[data-test="enable-user-${id(3)}"]`).exists()).toBe(true)
  })

  it('shows no writes to an account without user:write', async () => {
    const reader = {
      ...mockUser(mockDemoAccounts[1]!),
      isDemo: false,
      permissions: ['user:read'],
    }
    const { wrapper } = await openUsers('/users', reader)
    expect(wrapper.find('[data-test="add-user"]').exists()).toBe(false)
    expect(wrapper.find(`[data-test="edit-user-${id(2)}"]`).exists()).toBe(false)
    // The roles are not theirs to read (role:read), so there is nothing to filter by.
    expect(wrapper.find('.filters [data-test="user-role"]').exists()).toBe(false)
  })
})

describe('the Super Admin (SPEC 3.3)', () => {
  it('sees the coming-soon page: platform users are not built yet', async () => {
    const { wrapper } = await openUsers('/users', mockSuperAdmin)
    expect(wrapper.find('[data-test="coming-soon"]').exists()).toBe(true)
    expect(wrapper.find('[data-test="data-table"]').exists()).toBe(false)
  })
})

describe('adding a user (FR-U1)', () => {
  it('sends the fields and roles, then shows the temporary password once', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find('[data-test="add-user"]').trigger('click')
    await flushPromises()
    await type('user-email', ' pat@kauri.example ')
    await type('user-name', ' Pat New ')
    await type('user-job-title', 'Mechanic')
    await click('[data-test="role-org_user"]')
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).toEqual({
      email: 'pat@kauri.example',
      displayName: 'Pat New',
      phone: null,
      jobTitle: 'Mechanic',
      roles: [held(1).id],
    })
    await vi.waitFor(() =>
      expect(inBody('[data-test="temporary-password"]').textContent?.trim()).toBe(
        'Tmp7pass9word2Kx',
      ),
    )
    await vi.waitFor(() => expect(wrapper.text()).toContain('Pat New'))
  })

  it('gives a driver only the role ticked, and says when another lifts the limit to their vehicles', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find('[data-test="add-user"]').trigger('click')
    await flushPromises()
    await type('user-email', 'tom@kauri.example')
    await type('user-name', 'Tom Driver')
    await click('[data-test="role-driver"]')
    expect(exists('[data-test="roles-lift-limit"]')).toBe(false)
    await click('[data-test="role-org_user"]')
    expect(inBody('[data-test="roles-lift-limit"]').textContent).toContain('sees all vehicles')
    await click('[data-test="role-org_user"]')
    expect(exists('[data-test="roles-lift-limit"]')).toBe(false)
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).toMatchObject({ roles: [held(3).id] })
  })

  it("tells the built-in role from the organisation's own of the same name", async () => {
    server.use(
      http.get('/api/roles', () =>
        HttpResponse.json([
          { ...roles[3]!, templateCode: 'driver' },
          { ...roles[3]!, id: id(209), code: 'custom_driver', name: 'driver' },
          roles[1]!,
        ]),
      ),
    )
    const { wrapper } = await openUsers()
    await wrapper.find('[data-test="add-user"]').trigger('click')
    await flushPromises()
    const label = (code: string) => inBody(`[data-test="role-${code}"]`).textContent?.trim()
    expect([label('driver'), label('custom_driver'), label('org_user')]).toEqual([
      'Driver (built-in)',
      'driver',
      'Organisation User',
    ])
  })

  it('warns on editing a driver who also has a role for all vehicles, not a disabled one', async () => {
    api.users[1] = { ...api.users[1]!, roles: [held(1), held(3)] }
    api.users[0] = { ...api.users[0]!, roles: [held(2), held(3)] }
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="edit-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    expect(exists('[data-test="roles-lift-limit"]')).toBe(true)
    await click('[data-test="cancel"]')

    await wrapper.find(`[data-test="edit-user-${id(1)}"]`).trigger('click')
    await flushPromises()
    expect(exists('[data-test="roles-lift-limit"]')).toBe(false)
  })

  it('sends nothing without a role or with a bad email', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find('[data-test="add-user"]').trigger('click')
    await flushPromises()
    await type('user-email', 'not-an-email')
    await type('user-name', 'Pat')
    await click('[data-test="submit"]')

    expect(document.body.textContent).toContain('Enter a valid email.')
    expect(api.sent).toHaveLength(0)

    // No role is ticked for the admin, so a good email alone is not enough.
    await type('user-email', 'pat@kauri.example')
    await click('[data-test="submit"]')
    await vi.waitFor(() => expect(document.body.textContent).toContain('Choose at least one role.'))
    expect(api.sent).toHaveLength(0)
  })

  it("shows the API's refusal under the email", async () => {
    api.reply = problem(400, { errors: { email: ['This email is already used.'] } })
    const { wrapper } = await openUsers()
    await wrapper.find('[data-test="add-user"]').trigger('click')
    await flushPromises()
    await type('user-email', 'oscar@kauri.example')
    await type('user-name', 'Oscar Again')
    await click('[data-test="role-org_user"]')
    await click('[data-test="submit"]')

    await vi.waitFor(() =>
      expect(document.body.textContent).toContain('This email is already used.'),
    )
    expect(exists('[data-test="form-error"]')).toBe(false)
  })

  it('drops the password from the page once the dialog has closed', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find('[data-test="add-user"]').trigger('click')
    await flushPromises()
    await type('user-email', 'pat@kauri.example')
    await type('user-name', 'Pat New')
    await click('[data-test="role-org_user"]')
    await click('[data-test="submit"]')
    await vi.waitFor(() => expect(exists('[data-test="temporary-password"]')).toBe(true))

    await click('[data-test="password-done"]')
    // Test utils stub transitions, so the modal's after-leave (fired in a browser when the fade ends) is sent here.
    const dialog = wrapper.findComponent(UserPasswordDialog)
    dialog.findComponent(NModal).vm.$emit('after-leave')
    await flushPromises()

    expect(dialog.props('result')).toBeNull()
  })
})

describe('editing a user (FR-U2)', () => {
  it('starts from the user and sends the fields, roles and version', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="edit-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    expect((inBody('[data-test="user-name"] input') as HTMLInputElement).value).toBe('Oscar Driver')
    expect(exists('[data-test="user-email"]')).toBe(false)
    await click('[data-test="role-org_admin"]')
    await type('user-phone', '')
    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(1))
    expect(api.sent[0]!.body).toEqual({
      displayName: 'Oscar Driver',
      phone: null,
      jobTitle: 'Driver',
      roles: [held(1).id, held(0).id],
      rowVersion: 3,
    })
  })

  it('offers a disabled role only to a user who has it', async () => {
    api.users[1] = { ...api.users[1]!, roles: [held(1), held(2)] }
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="edit-user-${id(1)}"]`).trigger('click')
    await flushPromises()
    expect(exists('[data-test="role-org_user"]')).toBe(true)
    expect(exists('[data-test="role-custom_old"]')).toBe(false)
    await click('[data-test="cancel"]')

    await wrapper.find(`[data-test="edit-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    expect(inBody('[data-test="role-custom_old"]').textContent).toContain('Old role (disabled)')
  })

  it('explains the refusal to remove the last active Org Admin', async () => {
    api.reply = problem(409, { type: 'urn:fleetcheck:problem:last-org-admin' })
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="edit-user-${id(1)}"]`).trigger('click')
    await flushPromises()
    await click('[data-test="submit"]')

    await vi.waitFor(() =>
      expect(inBody('[data-test="form-error"]').textContent).toContain(
        'at least one active Organisation Admin',
      ),
    )
  })
})

describe('a user changed by someone else meanwhile (409)', () => {
  it('shows the drawer the user as now stored, and saves that with the new version', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="edit-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    await type('user-job-title', 'Typed over the old copy')
    // Another admin made Oscar an Org Admin after this drawer opened.
    api.users[1] = { ...api.users[1]!, roles: [held(0)], jobTitle: 'Lead', rowVersion: 8 }
    api.reply = problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    await click('[data-test="submit"]')
    await vi.waitFor(() =>
      expect((inBody('[data-test="user-job-title"] input') as HTMLInputElement).value).toBe('Lead'),
    )
    expect(inBody('[data-test="form-error"]').textContent).toContain('Someone else changed')

    await click('[data-test="submit"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(2))
    expect(api.sent[1]!.body).toEqual({
      displayName: 'Oscar Driver',
      phone: '021 555 0101',
      jobTitle: 'Lead',
      roles: [held(0).id],
      rowVersion: 8,
    })
  })

  it('reads the user again by ID when the change moved them out of the filtered list', async () => {
    const { wrapper } = await openUsers('/users?search=driver')
    await wrapper.find(`[data-test="disable-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    // Renamed meanwhile: no longer matches the search, so not on the page read again.
    api.users[1] = { ...api.users[1]!, displayName: 'Oscar Smith', rowVersion: 8 }
    api.reply = problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    await click('[data-test="action-confirm"]')
    // The new name shows that the user has been read again.
    await vi.waitFor(() =>
      expect(inBody('[data-test="action-text"]').textContent).toContain('Oscar Smith'),
    )

    await click('[data-test="action-confirm"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(2))
    expect(api.sent[1]!.body).toEqual({ rowVersion: 8 })
  })

  /** Holds the answer of the read by ID until `release`, which resolves once it has reached the page. */
  function holdTheReadById() {
    let open = () => {}
    const gate = new Promise<void>((resolve) => (open = resolve))
    let answered = false
    server.use(
      http.get('/api/users/:id', async ({ params }) => {
        await gate
        answered = true
        return HttpResponse.json(api.users.find((u) => u.id === params.id))
      }),
    )
    return async () => {
      open()
      await vi.waitFor(() => expect(answered).toBe(true))
      // The answer is on its way to the page: time for it to arrive and be applied.
      await new Promise((resolve) => setTimeout(resolve, 100))
      await flushPromises()
    }
  }

  it('keeps the dialog on the user opened since, when the earlier one is read late', async () => {
    const release = holdTheReadById()
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="reset-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    api.users[1] = { ...api.users[1]!, rowVersion: 8 }
    api.reply = problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    await click('[data-test="action-confirm"]')
    await vi.waitFor(() => expect(exists('[data-test="action-error"]')).toBe(true))
    await click('[data-test="action-cancel"]')
    await wrapper.find(`[data-test="enable-user-${id(3)}"]`).trigger('click')
    await flushPromises()

    await release()

    expect(inBody('[data-test="action-text"]').textContent).toContain('Dana Former')
    await click('[data-test="action-confirm"]')
    await vi.waitFor(() => expect(api.users[2]!.status).toBe('active'))
    expect(api.users[1]!.rowVersion).toBe(8)
  })

  it('keeps the drawer on adding a user, when the one edited before is read late', async () => {
    const release = holdTheReadById()
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="edit-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    api.users[1] = { ...api.users[1]!, rowVersion: 8 }
    api.reply = problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    await click('[data-test="submit"]')
    await vi.waitFor(() => expect(exists('[data-test="form-error"]')).toBe(true))
    await click('[data-test="cancel"]')
    await wrapper.find('[data-test="add-user"]').trigger('click')
    await flushPromises()

    await release()

    expect((inBody('[data-test="user-name"] input') as HTMLInputElement).value).toBe('')
  })
})

describe('disabling, enabling and resetting (FR-U1)', () => {
  it('disables after a confirmation that says the user is signed out', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="disable-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    expect(inBody('[data-test="action-text"]').textContent).toContain(
      'Oscar Driver will be signed out everywhere',
    )
    await click('[data-test="action-confirm"]')

    await vi.waitFor(() =>
      expect(api.sent).toEqual([{ method: 'POST', path: 'disable', body: { rowVersion: 3 } }]),
    )
    await vi.waitFor(() =>
      expect(wrapper.find(`[data-test="enable-user-${id(2)}"]`).exists()).toBe(true),
    )
  })

  it('enables a disabled user', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="enable-user-${id(3)}"]`).trigger('click')
    await flushPromises()
    await click('[data-test="action-confirm"]')

    await vi.waitFor(() => expect(api.sent[0]!.path).toBe('enable'))
    await vi.waitFor(() =>
      expect(wrapper.find(`[data-test="disable-user-${id(3)}"]`).exists()).toBe(true),
    )
  })

  it('resets the password and shows the new temporary password once', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="reset-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    await click('[data-test="action-confirm"]')

    await vi.waitFor(() =>
      expect(inBody('[data-test="temporary-password"]').textContent?.trim()).toBe(
        'New4temp8pass6Wq',
      ),
    )
    expect(inBody('[data-test="password-email"]').textContent).toBe('oscar@kauri.example')
  })

  it('says someone else changed the user on a 409 and reads the list again', async () => {
    api.reply = problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="disable-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    await click('[data-test="action-confirm"]')

    await vi.waitFor(() =>
      expect(inBody('[data-test="action-error"]').textContent).toContain('Someone else changed'),
    )
    expect(exists('[data-test="action-dialog"]')).toBe(true)
  })

  it('tries once more with the version read again after a 409', async () => {
    const { wrapper } = await openUsers()
    await wrapper.find(`[data-test="disable-user-${id(2)}"]`).trigger('click')
    await flushPromises()
    // Someone else changed Oscar after the list was read: the first try is refused, and the list read again.
    api.users[1] = { ...api.users[1]!, displayName: 'Oscar Smith', rowVersion: 8 }
    api.reply = problem(409, { type: 'urn:fleetcheck:problem:row-changed' })
    await click('[data-test="action-confirm"]')
    // The new name shows that the user has been read again.
    await vi.waitFor(() =>
      expect(inBody('[data-test="action-text"]').textContent).toContain('Oscar Smith'),
    )

    await click('[data-test="action-confirm"]')

    await vi.waitFor(() => expect(api.sent).toHaveLength(2))
    expect(api.sent.map((s) => s.body)).toEqual([{ rowVersion: 3 }, { rowVersion: 8 }])
    await vi.waitFor(() =>
      expect(wrapper.find(`[data-test="enable-user-${id(2)}"]`).exists()).toBe(true),
    )
  })
})
