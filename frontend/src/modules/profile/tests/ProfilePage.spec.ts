import { flushPromises, mount } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NDrawer, NForm } from 'naive-ui'
import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest'

import App from '@/App.vue'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockSuperAdmin, mockUser } from '@/mocks/auth'
import { handlers } from '@/mocks/handlers'
import { useAuthStore } from '@/modules/auth'
import { installAuth, uninstallAuth } from '@/shared/api/http'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import ChangePasswordDrawer from '../components/ChangePasswordDrawer.vue'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'
import { brand } from '@/shared/brand'

// The mock handlers, as in mock mode; a test that needs another answer replaces change-password.
const server = setupServer(...handlers)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  server.resetHandlers()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

type Account = 'org-admin' | 'super-admin'

async function openProfile({
  account = 'org-admin' as Account,
  isDemo = false,
  mustChangePassword = false,
} = {}) {
  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)
  const auth = useAuthStore(pinia)
  // Signed in (the route guard lets only a signed-in user in); the mock's tokens name the account.
  const user = account === 'super-admin' ? mockSuperAdmin : mockUser(mockDemoAccounts[0]!)
  auth.user = { ...user, isDemo, mustChangePassword }
  auth.accessToken = `mock-access-token:${mockDemoAccounts[0]!.email}`
  const router = createAppRouter()
  // The HTTP client adds the access token, as in the app (app/auth.ts). No session restore: the mock's
  // refresh cookie is not set, so a restore would sign this user out.
  installAuth({
    accessToken: () => auth.accessToken,
    refresh: () => auth.refresh(),
    sessionEnded: () => auth.clear(),
  })
  await router.push('/profile')
  await router.isReady()
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, createAppI18n()] },
    attachTo: document.body,
  })
  await flushPromises()
  return { wrapper, auth, router }
}

// The drawer is teleported to <body>, outside the wrapper.
const inBody = (selector: string) => document.body.querySelector<HTMLElement>(selector)
const text = (selector: string) => inBody(selector)?.textContent?.trim()

async function type(name: string, value: string) {
  const input = inBody(`[data-test="${name}"] input`) as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input'))
  await flushPromises()
}

async function openDrawer(wrapper: Awaited<ReturnType<typeof openProfile>>['wrapper']) {
  await wrapper.find('[data-test="change-password"]').trigger('click')
  await flushPromises()
  expect(inBody('[data-test="change-password-submit"]')).not.toBeNull()
}

// The form's drawer; on a phone the layout's menu is a drawer too.
const formDrawer = (wrapper: Awaited<ReturnType<typeof openProfile>>['wrapper']) =>
  wrapper.findComponent(FormDrawer).findComponent(NDrawer)

async function fill(current: string, next: string, confirm = next) {
  await type('current-password', current)
  await type('new-password', next)
  await type('confirm-password', confirm)
}

async function submit() {
  inBody('[data-test="change-password-submit"]')!.click()
  await flushPromises()
}

const feedback = (item: string) => text(`[data-test="${item}"] .n-form-item-feedback-wrapper`) ?? ''

/** Replaces change-password with this answer, and records every body sent. */
function answerChangePassword(answer: () => Response | Promise<Response>) {
  const bodies: unknown[] = []
  server.use(
    http.post('/api/auth/change-password', async ({ request }) => {
      bodies.push(await request.json())
      return answer()
    }),
  )
  return bodies
}

describe('ProfilePage (FR-A3)', () => {
  it('opens the form at once for a temporary password, then clears the mark and goes on (FR-A1)', async () => {
    answerChangePassword(() => new HttpResponse(null, { status: 204 }))
    const { wrapper, auth, router } = await openProfile({ mustChangePassword: true })

    expect(wrapper.find('[data-test="profile-temporary"]').text()).toContain(
      'You signed in with a temporary password.',
    )
    expect(formDrawer(wrapper).props('show')).toBe(true)

    await fill('temporary-password', 'my own password')
    await submit()

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('dashboard'))
    expect(auth.mustChangePassword).toBe(false)
  })

  it('shows no temporary-password notice and a closed form otherwise', async () => {
    const { wrapper } = await openProfile()

    expect(wrapper.find('[data-test="profile-temporary"]').exists()).toBe(false)
    expect(formDrawer(wrapper).props('show')).toBe(false)
  })

  it('shows the signed-in account: name, email, role and organisation', async () => {
    const { wrapper } = await openProfile()

    expect(wrapper.find('[data-test="page-title"]').text()).toBe('Profile')
    expect(wrapper.find('[data-test="profile-name"]').text()).toBe('Olivia Admin')
    expect(wrapper.find('[data-test="profile-email"]').text()).toBe(mockDemoAccounts[0]!.email)
    expect(wrapper.find('[data-test="profile-role"]').text()).toBe('Organisation Admin')
    expect(wrapper.find('[data-test="profile-organisation"]').text()).toBe('Kauri Freight')
  })

  it('shows "Platform" as the Super Admin\'s organisation, as the context pill does', async () => {
    const { wrapper } = await openProfile({ account: 'super-admin' })

    expect(wrapper.find('[data-test="profile-role"]').text()).toBe('Super Admin')
    expect(wrapper.find('[data-test="profile-organisation"]').text()).toBe('Platform')
  })

  it('does not offer a shared account a password change, and says why (FR-A4)', async () => {
    const { wrapper } = await openProfile({ isDemo: true })

    expect(wrapper.find('[data-test="change-password"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="profile-shared"]').text()).toBe(
      'This is a shared demo account, so its password cannot be changed.',
    )
  })

  it.each(['org-admin', 'super-admin'] as const)(
    'offers a non-shared account (%s) the password change',
    async (account) => {
      const { wrapper } = await openProfile({ account })

      expect(wrapper.find('[data-test="profile-shared"]').exists()).toBe(false)
      await openDrawer(wrapper)
    },
  )
})

describe('Change password form (FR-A3, docs/frontend.md Forms)', () => {
  it('sends the current and new password, closes, says so, and keeps this session signed in', async () => {
    const bodies = answerChangePassword(() => new HttpResponse(null, { status: 204 }))
    const { wrapper, auth } = await openProfile()
    await openDrawer(wrapper)

    await fill('old-password', 'a new password')
    await submit()

    await vi.waitFor(() =>
      expect(document.body.textContent).toContain(
        'Password changed. Your other sessions are signed out.',
      ),
    )
    // The confirmation is checked here only; the API gets the two fields its contract names.
    expect(bodies).toEqual([{ currentPassword: 'old-password', newPassword: 'a new password' }])
    expect(formDrawer(wrapper).props('show')).toBe(false)
    expect(auth.user).not.toBeNull()
  })

  it.each([
    ['nothing typed', '', '', '', 'current-password-item', 'Enter your current password.'],
    [
      'only spaces as the current password',
      '   ',
      'a new password',
      'a new password',
      'current-password-item',
      'Enter your current password.',
    ],
    [
      'a current password over 256 characters',
      'x'.repeat(257),
      'a new password',
      'a new password',
      'current-password-item',
      'At most 256 characters.',
    ],
    [
      'only spaces as the new password',
      'old-password',
      ' '.repeat(8),
      ' '.repeat(8),
      'new-password-item',
      'Enter a new password.',
    ],
    [
      'a new password of 7 characters',
      'old-password',
      '1234567',
      '1234567',
      'new-password-item',
      'Use 8 to 256 characters.',
    ],
    [
      'a new password of 257 characters',
      'old-password',
      'x'.repeat(257),
      'x'.repeat(257),
      'new-password-item',
      'Use 8 to 256 characters.',
    ],
    [
      'a new password of 129 emoji, 258 characters as the API counts',
      'old-password',
      '🚚'.repeat(129),
      '🚚'.repeat(129),
      'new-password-item',
      'Use 8 to 256 characters.',
    ],
    [
      'the same password as the current one',
      'old-password',
      'old-password',
      'old-password',
      'new-password-item',
      'The new password must differ from the current one.',
    ],
    [
      'a confirmation that does not match',
      'old-password',
      'a new password',
      'a new passw0rd',
      'confirm-password-item',
      'The two new passwords do not match.',
    ],
  ])(
    "refuses %s with the API's rules, sending nothing",
    async (_case, current, next, confirm, item, message) => {
      const bodies = answerChangePassword(() => new HttpResponse(null, { status: 204 }))
      const { wrapper } = await openProfile()
      await openDrawer(wrapper)

      await fill(current, next, confirm)
      await submit()

      await vi.waitFor(() => expect(feedback(item)).toBe(message))
      expect(bodies).toEqual([])
    },
  )

  it('accepts a new password of exactly 8 and of exactly 256 characters', async () => {
    const bodies = answerChangePassword(() => new HttpResponse(null, { status: 204 }))
    const { wrapper } = await openProfile()

    // Four emoji are eight characters as the API counts them.
    for (const next of ['12345678', 'y'.repeat(256), '🚚'.repeat(4)]) {
      await openDrawer(wrapper)
      await fill('old-password', next)
      await submit()
      // Accepted: the drawer closes once the answer is in.
      await vi.waitFor(() => expect(formDrawer(wrapper).props('show')).toBe(false))
    }

    expect(bodies).toEqual([
      { currentPassword: 'old-password', newPassword: '12345678' },
      { currentPassword: 'old-password', newPassword: 'y'.repeat(256) },
      { currentPassword: 'old-password', newPassword: '🚚'.repeat(4) },
    ])
  })

  it("shows the API's field error under its input: a wrong current password", async () => {
    answerChangePassword(() =>
      HttpResponse.json(
        {
          status: 400,
          title: 'One or more validation errors occurred.',
          errors: { currentPassword: ['The current password is not correct.'] },
        },
        { status: 400 },
      ),
    )
    const { wrapper } = await openProfile()
    await openDrawer(wrapper)

    await fill('wrong-password', 'a new password')
    await submit()

    await vi.waitFor(() =>
      expect(feedback('current-password-item')).toBe('The current password is not correct.'),
    )
    // Still open, so the user can correct it.
    expect(formDrawer(wrapper).props('show')).toBe(true)
  })

  it.each([
    [403, 'The password of this account cannot be changed.'],
    [429, 'Too many attempts. Please wait a minute and try again.'],
    [500, 'The password could not be changed. Please try again in a moment.'],
    [0, `${brand.name} could not be reached. Please try again in a moment.`],
  ])('shows a %i at the top of the form', async (status, message) => {
    // 0: no answer came at all.
    answerChangePassword(() =>
      status === 0
        ? HttpResponse.error()
        : HttpResponse.json(
            { status, title: 'Refused' },
            { status, headers: { 'Retry-After': '60' } },
          ),
    )
    const { wrapper } = await openProfile()
    await openDrawer(wrapper)

    await fill('old-password', 'a new password')
    await submit()

    await vi.waitFor(() => expect(text('[data-test="change-password-error"]')).toBe(message))
    expect(formDrawer(wrapper).props('show')).toBe(true)
  })

  it('shows a refused request in mock mode, where no password changes: the mock answers 403', async () => {
    const { wrapper } = await openProfile()
    await openDrawer(wrapper)

    await fill('old-password', 'a new password')
    await submit()

    await vi.waitFor(() =>
      expect(text('[data-test="change-password-error"]')).toBe(
        'The password of this account cannot be changed.',
      ),
    )
  })

  it('disables the submit button while saving, so the form cannot be sent twice', async () => {
    let release!: () => void
    const held = new Promise<void>((resolve) => (release = resolve))
    const bodies = answerChangePassword(async () => {
      await held
      return new HttpResponse(null, { status: 204 })
    })
    const { wrapper } = await openProfile()
    await openDrawer(wrapper)
    await fill('old-password', 'a new password')

    await submit()
    // The request has reached the server, which holds its answer.
    await vi.waitFor(() => expect(bodies).toHaveLength(1))
    const button = inBody('[data-test="change-password-submit"]') as HTMLButtonElement
    expect(button.disabled).toBe(true)
    button.click()
    await flushPromises()
    expect(bodies).toHaveLength(1)

    release()
    await vi.waitFor(() => expect(formDrawer(wrapper).props('show')).toBe(false))
  })

  it('is emptied when it closes, so no password stays in the page', async () => {
    const { wrapper } = await openProfile()
    await openDrawer(wrapper)
    await fill('old-password', 'a new password')
    const model = wrapper.findComponent(ChangePasswordDrawer).findComponent(NForm).props('model')
    expect(model).toMatchObject({ currentPassword: 'old-password' })

    inBody('[data-test="change-password-cancel"]')!.click()
    await flushPromises()
    // Looked at before it opens again, which empties it too.
    expect(model).toEqual({ currentPassword: '', newPassword: '', confirmPassword: '' })
    await openDrawer(wrapper)

    for (const name of ['current-password', 'new-password', 'confirm-password']) {
      expect((inBody(`[data-test="${name}"] input`) as HTMLInputElement).value).toBe('')
    }
  })
})

describe('FormDrawer (docs/design-system.md, section 4.2)', () => {
  it.each([
    [1440, 560],
    [1024, 560],
    [1023, '80%'],
    [768, '80%'],
    [767, '100%'],
    [360, '100%'],
  ])('at %i px is %s wide', async (width, expected) => {
    setViewport(width)
    const { wrapper } = await openProfile()
    await openDrawer(wrapper)

    expect(formDrawer(wrapper).props('width')).toBe(expected)
  })
})
