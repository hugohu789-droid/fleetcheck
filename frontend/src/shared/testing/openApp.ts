import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { vi } from 'vitest'

import App from '@/App.vue'
import { appDirectives } from '@/app/directives'
import { createAppI18n } from '@/app/i18n'
import { createAppRouter } from '@/app/router'
import { mockDemoAccounts, mockSuperAdmin, mockUser } from '@/mocks/auth'
import { useAuthStore } from '@/modules/auth'
import { installAuth } from '@/shared/api/http'

/** How long a test waits for a page to load: longer than `vi.waitFor`'s 1 second, which a busy machine can exceed. */
export const pageLoad = { timeout: 10_000 }

/**
 * The whole app at `path`, signed in as Kauri Freight's shared account with `role` (or the Super Admin), once an
 * element matching `loaded` is shown. For page tests of modules built against the real API, which answer their own
 * calls with MSW. `me`: what else differs in the signed-in user.
 */
export async function openAppAs(
  role: string,
  path: string,
  loaded: string,
  permissions?: string[],
  me: Partial<NonNullable<ReturnType<typeof useAuthStore>['user']>> = {},
) {
  const pinia = createPinia()
  const auth = useAuthStore(pinia)
  const account = mockDemoAccounts.find(
    (a) => a.role === role && a.organisation === 'Kauri Freight',
  )
  auth.user = account ? mockUser(account) : { ...mockSuperAdmin, isDemo: false }
  if (permissions) auth.user = { ...auth.user, permissions }
  auth.user = { ...auth.user, ...me }
  auth.accessToken = 'test-access-token'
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
    if (!wrapper.find(loaded).exists()) throw new Error('not loaded')
  }, pageLoad)
  await flushPromises()
  return { wrapper, router }
}
