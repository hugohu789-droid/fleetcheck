import { flushPromises } from '@vue/test-utils'
import { delay, http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

import { api, id, openAsSuperAdmin, organisationHandlers, resetApi } from './organisationTestApp'

// The users on an organisation's page, for the Super Admin (specs/users.md, An organisation's users, task 3).

const server = setupServer(...handlers, ...organisationHandlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  resetApi()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

// Drawers and dialogs are teleported to the body.
const inBody = (selector: string) => {
  const element = document.body.querySelector(selector)
  if (!element) throw new Error(`no ${selector}`)
  return element as HTMLElement
}
async function click(selector: string) {
  inBody(selector).click()
  await flushPromises()
}
async function type(name: string, value: string) {
  const input = inBody(`[data-test="${name}"] input`) as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input'))
  input.dispatchEvent(new Event('blur'))
  await flushPromises()
}

const olivia = id(51)
const dana = id(52)
const shared = id(53)

async function openHarbour() {
  const { wrapper, router } = await openAsSuperAdmin(`/tenants/${id(2)}`)
  const card = () => wrapper.find('[data-test="organisation-users"]')
  await vi.waitFor(() => expect(card().text()).toContain('Olivia Admin'))
  return { wrapper, router, card }
}

describe("an organisation's users (Super Admin)", () => {
  it("lists this organisation's users, with no edit and no buttons on a shared account", async () => {
    const { card } = await openHarbour()
    expect(card().text()).toContain('Dana Former')
    // Olivia's and Dana's whole rows: name, email, roles, status and last sign-in; then the shared tag.
    const rows = card().findAll('tbody tr')
    expect(rows).toHaveLength(3)
    for (const text of ['olivia@harbour.example', 'Organisation Admin', 'Active', '12 Dec 2026']) {
      expect(rows[0]!.text()).toContain(text)
    }
    for (const text of ['dana@harbour.example', 'Organisation User', 'Disabled', 'Never']) {
      expect(rows[1]!.text()).toContain(text)
    }
    expect(card().findAll('[data-test="shared-tag"]')).toHaveLength(1)
    expect(rows[2]!.find('[data-test="shared-tag"]').exists()).toBe(true)
    expect(card().text()).not.toContain('Sam Reid')
    expect(card().find(`[data-test="disable-user-${olivia}"]`).exists()).toBe(true)
    expect(card().find(`[data-test="enable-user-${dana}"]`).exists()).toBe(true)
    expect(card().find('[data-test^="edit-user"]').exists()).toBe(false)
    expect(card().find(`[data-test$="-user-${shared}"]`).exists()).toBe(false)
  })

  it('adds an Org Admin, with no roles to choose, and shows the password once', async () => {
    const { wrapper, card } = await openHarbour()
    await wrapper.find('[data-test="add-admin"]').trigger('click')
    await flushPromises()
    expect(document.body.querySelector('[data-test="user-roles"]')).toBeNull()
    await type('user-email', 'new@harbour.example')
    await type('user-name', 'Nia New')
    await click('[data-test="submit"]')

    await vi.waitFor(() =>
      expect(inBody('[data-test="temporary-password"]').textContent).toContain('Tmp7pass9word2Kx'),
    )
    expect(api.sent).toEqual([
      {
        method: 'POST',
        path: 'add-admin',
        body: { email: 'new@harbour.example', displayName: 'Nia New', phone: null, jobTitle: null },
      },
    ])
    await vi.waitFor(() => expect(card().text()).toContain('Nia New'))
  })

  it("does not take a search typed just before to another organisation's list", async () => {
    const { wrapper, router } = await openHarbour()
    // The next organisation answers late, so this list is still on screen when the typing pause ends.
    server.use(
      http.get('/api/platform/organisations/:id', async () => {
        await delay(600)
        return undefined
      }),
    )
    await wrapper.find('[data-test="user-search"] input').setValue('dana')
    await router.push(`/tenants/${id(1)}`)
    await delay(450)

    expect(router.currentRoute.value.fullPath).toBe(`/tenants/${id(1)}`)
  })

  it('shows an email already used under its field', async () => {
    const { wrapper } = await openHarbour()
    await wrapper.find('[data-test="add-admin"]').trigger('click')
    await flushPromises()
    await type('user-email', 'used@harbour.example')
    await type('user-name', 'Nia New')
    api.reply = HttpResponse.json(
      { status: 400, title: 'Invalid', errors: { email: ['This email is already used.'] } },
      { status: 400 },
    )
    await click('[data-test="submit"]')

    await vi.waitFor(() =>
      expect(document.body.textContent).toContain('This email is already used.'),
    )
  })

  it('resets a password with the version read', async () => {
    const { wrapper } = await openHarbour()
    await wrapper.find(`[data-test="reset-user-${olivia}"]`).trigger('click')
    await flushPromises()
    await click('[data-test="action-confirm"]')

    await vi.waitFor(() =>
      expect(inBody('[data-test="temporary-password"]').textContent).toContain('New4temp8pass6Wq'),
    )
    expect(api.sent).toEqual([
      { method: 'POST', path: `${olivia}/reset-password`, body: { rowVersion: 3 } },
    ])
  })

  it('enables a disabled user', async () => {
    const { wrapper, card } = await openHarbour()
    await wrapper.find(`[data-test="enable-user-${dana}"]`).trigger('click')
    await flushPromises()
    await click('[data-test="action-confirm"]')

    await vi.waitFor(() =>
      expect(card().find(`[data-test="disable-user-${dana}"]`).exists()).toBe(true),
    )
  })

  it('says why the last active Org Admin cannot be disabled', async () => {
    const { wrapper } = await openHarbour()
    await wrapper.find(`[data-test="disable-user-${olivia}"]`).trigger('click')
    await flushPromises()
    api.reply = HttpResponse.json(
      { status: 409, title: 'Refused', type: 'urn:fleetcheck:problem:last-org-admin' },
      { status: 409 },
    )
    await click('[data-test="action-confirm"]')

    await vi.waitFor(() =>
      expect(inBody('[data-test="action-error"]').textContent).toContain(
        'at least one active Organisation Admin',
      ),
    )
  })

  it("shows another organisation's own users when the page moves to it", async () => {
    const { router, card } = await openHarbour()
    await router.push(`/tenants/${id(3)}`)

    await vi.waitFor(() => expect(card().text()).toContain('Sam Reid'))
    expect(card().text()).not.toContain('Olivia Admin')
  })

  it('shows the users as cards on a phone', async () => {
    setViewport(360)
    const { card } = await openHarbour()
    expect(card().findAll('[data-test="data-card"]')).toHaveLength(3)
  })
})
