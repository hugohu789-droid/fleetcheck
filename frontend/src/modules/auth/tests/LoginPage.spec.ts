import { flushPromises, mount } from '@vue/test-utils'
import { delay, http, HttpResponse } from 'msw'
import { NAlert } from 'naive-ui'
import { setupServer } from 'msw/node'
import { createPinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'

import App from '@/App.vue'
import { setupAuth } from '@/app/auth'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockDemoPassword, resetMockSession } from '@/mocks/auth'
import { handlers } from '@/mocks/handlers'
import { useAuthStore } from '@/modules/auth'
import { uninstallAuth } from '@/shared/api/http'
import { resetMedia, setViewport } from '@/shared/testing/matchMedia'
import { brand } from '@/shared/brand'

// The same MSW handlers as mock mode, so these tests also check that mock mode can sign in. The dashboard a
// signed-in user lands on is built against the real API (Demo v1) and has no mock handler, so it is answered here.
const emptyDashboard = {
  complianceCounts: { ok: 0, dueSoon: 0, overdue: 0, unknown: 0 },
  notRoadLegalCount: 0,
  dueByObligation: [],
  next30Days: [],
}
const server = setupServer(
  ...handlers,
  http.get('/api/dashboard', () => HttpResponse.json(emptyDashboard)),
  http.get('/api/todos', () => HttpResponse.json({ items: [], total: 0, page: 1, pageSize: 5 })),
)

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => resetMockSession())
afterEach(() => {
  server.resetHandlers()
  uninstallAuth()
  resetMedia()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

async function openLoginPage() {
  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)
  const router = createAppRouter()
  setupAuth(pinia, router)
  await router.push('/login')
  await router.isReady()
  const wrapper = mount(App, {
    global: { plugins: [pinia, router, createAppI18n()] },
    attachTo: document.body,
  })
  await flushPromises()
  return { wrapper, router, auth: useAuthStore(pinia) }
}

function inputValue(wrapper: Awaited<ReturnType<typeof openLoginPage>>['wrapper'], name: string) {
  return (wrapper.find(`[data-test="${name}"] input`).element as HTMLInputElement).value
}

describe('LoginPage layout (docs/design-system.md, section 7.1)', () => {
  // The page's parts in reading order, which is also the order on screen.
  // The page is attached to <body> (openLoginPage).
  const parts = () =>
    Array.from(
      document.body.querySelectorAll<HTMLElement>(
        '[data-test="brand-panel"], [data-test="login-form"]',
      ),
    ).map((el) => el.dataset.test)

  it('from 1024 px shows two columns: the brand panel on the left, the form on the right', async () => {
    setViewport(1024)
    const { wrapper } = await openLoginPage()

    expect(wrapper.find('[data-test="sign-in-page"]').classes()).toContain('wide')
    expect(parts()).toEqual(['brand-panel', 'login-form'])
    const mark = wrapper.find('[data-test="brand-panel"]')
    expect(mark.find('[data-test="brand-name"]').text()).toBe(brand.name)
    expect(mark.findAll('[data-test="brand-line"]').map((line) => line.text())).toEqual([
      'Works out which rules apply to each vehicle: WoF, CoF, Rego, RUC and more.',
      'Warns you before anything falls due.',
      'Keeps records, costs and drivers together for each vehicle.',
    ])
  })

  it.each([1023, 768, 360])('below 1024 px shows one column, form first (%i px)', async (width) => {
    setViewport(width)
    const { wrapper } = await openLoginPage()

    expect(wrapper.find('[data-test="sign-in-page"]').classes()).not.toContain('wide')
    expect(parts()).toEqual(['login-form', 'brand-panel'])
  })

  it('groups the demo accounts by organisation, with no platform account (FR-A4)', async () => {
    const { wrapper } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))

    const groups = wrapper
      .findAll('[data-test="demo-group"]')
      .map((group) => [
        group.find('[data-test="demo-group-name"]').text(),
        group.findAll('[data-test="demo-account"]').map((card) => card.find('.name').text()),
      ])
    expect(groups).toEqual([
      ['Kauri Freight', ['Olivia Admin', 'Oscar User']],
      ['Harbour Rentals', ['Bella Admin', 'Ben User']],
    ])
    // The group says the organisation, so each card says only the role.
    expect(wrapper.findAll('[data-test="demo-account"]')[0]!.text()).toContain('Organisation Admin')
    expect(wrapper.findAll('[data-test="demo-account"]')[0]!.text()).not.toContain('Kauri Freight')
  })

  it('shows the wake-up note as an info alert', async () => {
    const { wrapper } = await openLoginPage()

    // Naive UI shows the alert type in no class or attribute, so read the component's prop.
    const note = wrapper
      .findAllComponents(NAlert)
      .find((alert) => alert.vm.$attrs['data-test'] === 'wake-up-note')
    expect(note?.props('type')).toBe('info')
  })
})

describe('LoginPage', () => {
  it('lists the four demo accounts with the Org Admin of the first organisation pre-selected', async () => {
    const { wrapper } = await openLoginPage()

    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))
    expect(wrapper.text()).toContain('Kauri Freight')
    expect(inputValue(wrapper, 'email')).toBe(mockDemoAccounts[0]!.email)
    expect(inputValue(wrapper, 'password')).toBe(mockDemoPassword)
    const selected = wrapper
      .findAll('[data-test="demo-account"]')
      .filter((row) => row.find('[data-test="demo-selected"]').exists())
    expect(selected).toHaveLength(1)
    expect(selected[0]!.text()).toContain(mockDemoAccounts[0]!.displayName)
  })

  it('says the demo may take about 30 seconds to wake up', async () => {
    const { wrapper } = await openLoginPage()
    // After the list has loaded: the note is for demo mode, not only for while the list loads.
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))

    expect(wrapper.find('[data-test="wake-up-note"]').text()).toContain('30 seconds')
  })

  it('keeps an email the visitor typed before a slow demo list arrives', async () => {
    server.use(
      http.get('/api/auth/demo-accounts', async () => {
        await delay(200)
        return HttpResponse.json(mockDemoAccounts)
      }),
    )
    const { wrapper } = await openLoginPage()

    await wrapper.find('[data-test="email"] input').setValue('typed@example.com')
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))

    expect(inputValue(wrapper, 'email')).toBe('typed@example.com')
  })

  it('signs in with one click on a demo account and opens the dashboard', async () => {
    const { wrapper, router, auth } = await openLoginPage()
    const ben = mockDemoAccounts[3]!
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))

    await wrapper.findAll('[data-test="demo-sign-in"]')[3]!.trigger('click')

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('dashboard'))
    expect(auth.user?.email).toBe(ben.email)
    await flushPromises()
    expect(wrapper.find('[data-test="user-name"]').text()).toBe(ben.displayName)
  })

  it('signs in with the pre-selected account from the form', async () => {
    const { wrapper, router, auth } = await openLoginPage()
    await vi.waitFor(() => expect(inputValue(wrapper, 'email')).not.toBe(''))

    await wrapper.find('form').trigger('submit')

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('dashboard'))
    expect(auth.user?.email).toBe(mockDemoAccounts[0]!.email)
  })

  it('shows an error for a wrong password and stays on the page', async () => {
    const { wrapper, router } = await openLoginPage()
    await vi.waitFor(() => expect(inputValue(wrapper, 'email')).not.toBe(''))
    await wrapper.find('[data-test="password"] input').setValue('wrong')

    await wrapper.find('form').trigger('submit')

    await vi.waitFor(() => expect(wrapper.find('[data-test="login-error"]').exists()).toBe(true))
    expect(wrapper.find('[data-test="login-error"]').text()).toBe(
      'The email or password is not correct.',
    )
    expect(router.currentRoute.value.name).toBe('login')
  })

  it('shows the server field errors under their inputs', async () => {
    server.use(
      http.post('/api/auth/login', () =>
        HttpResponse.json(
          { status: 400, errors: { email: ['Email is not valid.'] } },
          { status: 400 },
        ),
      ),
    )
    const { wrapper } = await openLoginPage()
    await vi.waitFor(() => expect(inputValue(wrapper, 'email')).not.toBe(''))

    await wrapper.find('form').trigger('submit')

    // Under the email input, not in the alert at the top of the form.
    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="email-item"]').text()).toContain('Email is not valid.'),
    )
    expect(wrapper.find('[data-test="password-item"]').text()).not.toContain('Email is not valid.')
    expect(wrapper.find('[data-test="login-error"]').exists()).toBe(false)
  })

  it('checks the form before sending it: an empty form sends no request', async () => {
    const logins = vi.fn()
    server.use(
      http.get('/api/auth/demo-accounts', () =>
        HttpResponse.json({ status: 404 }, { status: 404 }),
      ),
      http.post('/api/auth/login', () => {
        logins()
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )
    const { wrapper } = await openLoginPage()

    await wrapper.find('form').trigger('submit')

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="email-item"]').text()).toContain('Enter your email.'),
    )
    expect(wrapper.find('[data-test="password-item"]').text()).toContain('Enter your password.')
    await flushPromises()
    expect(logins).not.toHaveBeenCalled()
  })

  it('refuses an email longer than the API accepts (254 characters)', async () => {
    const logins = vi.fn()
    server.use(
      http.post('/api/auth/login', () => {
        logins()
        return HttpResponse.json({ status: 401 }, { status: 401 })
      }),
    )
    const { wrapper } = await openLoginPage()
    await vi.waitFor(() => expect(inputValue(wrapper, 'email')).not.toBe(''))
    await wrapper.find('[data-test="email"] input').setValue(`${'a'.repeat(250)}@x.nz`)

    await wrapper.find('form').trigger('submit')

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="email-item"]').text()).toContain('At most 254 characters.'),
    )
    await flushPromises()
    expect(logins).not.toHaveBeenCalled()
  })

  it('asks the visitor to wait when the API refuses for too many attempts (FR-A1, 429)', async () => {
    server.use(
      http.post('/api/auth/login', () =>
        HttpResponse.json(
          { status: 429, title: 'Too many sign-in attempts.' },
          { status: 429, headers: { 'Retry-After': '42' } },
        ),
      ),
    )
    const { wrapper, router } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))

    await wrapper.find('[data-test="sign-in"]').trigger('click')

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="login-error"]').text()).toBe(
        'Too many sign-in attempts. Please wait a minute and try again.',
      ),
    )
    expect(router.currentRoute.value.name).toBe('login')
  })

  it("says the organisation's access is suspended when the API refuses for that (FR-A1, 403)", async () => {
    server.use(
      http.post('/api/auth/login', () =>
        HttpResponse.json(
          {
            status: 403,
            title: 'Forbidden',
            type: 'urn:fleetcheck:problem:organisation-suspended',
          },
          { status: 403 },
        ),
      ),
    )
    const { wrapper, router } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))

    await wrapper.find('[data-test="sign-in"]').trigger('click')

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="login-error"]').text()).toBe(
        `Your organisation's access has been suspended. Contact ${brand.name} support.`,
      ),
    )
    expect(router.currentRoute.value.name).toBe('login')
  })

  it('says something went wrong when the server fails', async () => {
    server.use(http.post('/api/auth/login', () => HttpResponse.json({}, { status: 500 })))
    const { wrapper } = await openLoginPage()
    await vi.waitFor(() => expect(inputValue(wrapper, 'email')).not.toBe(''))

    await wrapper.find('form').trigger('submit')

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="login-error"]').text()).toBe(
        'Something went wrong. Please try again in a moment.',
      ),
    )
  })

  it('says the app could not be reached when no answer comes', async () => {
    server.use(http.post('/api/auth/login', () => HttpResponse.error()))
    const { wrapper } = await openLoginPage()
    await vi.waitFor(() => expect(inputValue(wrapper, 'email')).not.toBe(''))

    await wrapper.find('form').trigger('submit')

    await vi.waitFor(() =>
      expect(wrapper.find('[data-test="login-error"]').text()).toContain('could not be reached'),
    )
  })

  it('fills the form with the first account the API lists', async () => {
    // Whatever the order, the API's first entry is the starting account (DemoAccounts.All).
    const reordered = [mockDemoAccounts[3]!, ...mockDemoAccounts.filter((_, i) => i !== 3)]
    server.use(http.get('/api/auth/demo-accounts', () => HttpResponse.json(reordered)))

    const { wrapper } = await openLoginPage()

    await vi.waitFor(() => expect(inputValue(wrapper, 'email')).toBe(reordered[0]!.email))
  })

  it('opens the login page when the session has ended and cannot be refreshed', async () => {
    const { wrapper, router, auth } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))
    await wrapper.findAll('[data-test="demo-sign-in"]')[0]!.trigger('click')
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('dashboard'))
    // The access token has expired and the refresh token is gone (revoked elsewhere).
    server.use(
      http.get('/api/dashboard', () => HttpResponse.json({ status: 401 }, { status: 401 })),
      http.get('/api/todos', () => HttpResponse.json({ status: 401 }, { status: 401 })),
      http.post('/api/auth/refresh', () => HttpResponse.json({ status: 401 }, { status: 401 })),
    )

    // Away and back, so the dashboard loads again and makes the call that gets the 401.
    await router.push('/profile')
    await router.push('/')

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('login'))
    expect(auth.isSignedIn).toBe(false)
  })

  it('disables signing in while a sign-in is running', async () => {
    server.use(
      http.post('/api/auth/login', async () => {
        await delay('infinite')
        return HttpResponse.json({})
      }),
    )
    const { wrapper } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))

    await wrapper.find('form').trigger('submit')
    await flushPromises()

    expect(wrapper.find('[data-test="sign-in"]').attributes('disabled')).toBeDefined()
    for (const button of wrapper.findAll('[data-test="demo-sign-in"]')) {
      expect(button.attributes('disabled')).toBeDefined()
    }
  })

  it('outside demo mode shows neither the demo accounts nor the wake-up note', async () => {
    server.use(
      http.get('/api/auth/demo-accounts', () =>
        HttpResponse.json({ status: 404 }, { status: 404 }),
      ),
    )

    const { wrapper } = await openLoginPage()

    // The note shows while the list loads; wait for the 404 to hide it, not for a fixed time.
    await vi.waitFor(() => expect(wrapper.find('[data-test="wake-up-note"]').exists()).toBe(false))
    expect(wrapper.find('[data-test="demo-account"]').exists()).toBe(false)
    expect(inputValue(wrapper, 'email')).toBe('')
  })

  it('offers a retry when the demo accounts cannot be loaded', async () => {
    let fail = true
    server.use(
      http.get('/api/auth/demo-accounts', () =>
        fail
          ? HttpResponse.json({ status: 500 }, { status: 500 })
          : HttpResponse.json(mockDemoAccounts),
      ),
    )
    const { wrapper } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.find('[data-test="demo-error"]').exists()).toBe(true))

    fail = false
    await wrapper.find('[data-test="demo-retry"]').trigger('click')

    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))
  })
})

// Sign out is in the user menu, which Naive UI renders in <body>.
async function signOutFromUserMenu(wrapper: {
  find(selector: string): { trigger(event: string): Promise<void> }
}) {
  await wrapper.find('[data-test="user-menu"]').trigger('click')
  await vi.waitFor(() =>
    expect(document.body.querySelector('[data-test="sign-out"]')).not.toBeNull(),
  )
  document.body.querySelector<HTMLElement>('[data-test="sign-out"]')!.click()
}

describe('Sign out', () => {
  it('keeps the session and says so when sign-out cannot reach the server', async () => {
    const { wrapper, router, auth } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))
    await wrapper.findAll('[data-test="demo-sign-in"]')[0]!.trigger('click')
    await vi.waitFor(() => expect(wrapper.find('[data-test="user-menu"]').exists()).toBe(true))
    server.use(http.post('/api/auth/logout', () => HttpResponse.error()))

    await signOutFromUserMenu(wrapper)

    await vi.waitFor(() => expect(document.body.textContent).toContain('you are still signed in'))
    expect(router.currentRoute.value.name).toBe('dashboard')
    expect(auth.isSignedIn).toBe(true)
  })

  it('signs out from the header and returns to the login page', async () => {
    const { wrapper, router, auth } = await openLoginPage()
    await vi.waitFor(() => expect(wrapper.findAll('[data-test="demo-account"]')).toHaveLength(4))
    await wrapper.findAll('[data-test="demo-sign-in"]')[0]!.trigger('click')
    await vi.waitFor(() => expect(wrapper.find('[data-test="user-menu"]').exists()).toBe(true))

    await signOutFromUserMenu(wrapper)

    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('login'))
    expect(auth.isSignedIn).toBe(false)
    expect(auth.accessToken).toBeNull()
    // Signed out at the server too: the refresh-token cookie no longer restores a session.
    expect(await auth.restoreSession()).toBe(false)
  })
})
