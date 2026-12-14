import { defineStore } from 'pinia'
import { computed, ref, watch } from 'vue'

import { errorStatus } from '@/shared/api/errors'
import { refreshOnce, runningRefresh } from '@/shared/api/http'
import { setOrganisationTimeZone } from '@/shared/utils/dates'

import * as api from '../api/auth'
import type { LoginRequest, SignedInUser } from '../api/auth'

/**
 * The signed-in user and the access token (SPEC 6.3). The token lives in memory only, never in web
 * storage, so an injected script cannot read it from there; after a reload the session is restored
 * from the HttpOnly refresh-token cookie (restoreSession).
 */
export const useAuthStore = defineStore('auth', () => {
  const accessToken = ref<string | null>(null)
  const user = ref<SignedInUser | null>(null)
  // "Today" and event times are the organisation's. At once, so the page the sign-in opens already has it.
  watch(user, (current) => setOrganisationTimeZone(current?.timeZone), {
    immediate: true,
    flush: 'sync',
  })
  // The session restore started at page load, while it runs (see login).
  let restoring: Promise<boolean> | null = null

  const isSignedIn = computed(() => user.value !== null)
  const permissions = computed(() => new Set(user.value?.permissions ?? []))
  // Signed in with a temporary password (FR-A1): the API refuses everything but changing it, so the route
  // guard keeps the user on the profile page until it is changed.
  const mustChangePassword = computed(() => user.value?.mustChangePassword ?? false)

  // Receipts and photos: on where the API has a folder for them, which the live site does not.
  const filesEnabled = computed(() => user.value?.filesEnabled ?? false)

  function hasPermission(code: string) {
    return permissions.value.has(code)
  }

  /** After the password is changed: the API has cleared the mark, so the other pages open again. */
  function passwordChanged() {
    if (user.value) {
      user.value = { ...user.value, mustChangePassword: false }
    }
  }

  /** The API says the account must change its password (FR-A1): the guard keeps it on the profile page. */
  function passwordChangeRequired() {
    if (user.value) {
      user.value = { ...user.value, mustChangePassword: true }
    }
  }

  function clear() {
    accessToken.value = null
    user.value = null
  }

  /** Signs in; throws the API error (401 wrong credentials, 400 invalid input) for the page to show. */
  async function login(request: LoginRequest) {
    // A restore still running (the API can take 30 seconds to wake) would finish after this sign-in and
    // replace it: its 401 would sign the visitor out, or its token, for the cookie's earlier account,
    // would replace this one. So the sign-in waits for it, then replaces whatever it found. The same
    // holds for a refresh already running when the sign-in starts, such as one a 401 started (it ends in
    // a cleared session or the old account's token). A refresh that starts after this point is not waited
    // for; the login page makes only anonymous calls, so none is expected there.
    await restoring?.catch(() => false)
    await runningRefresh()?.catch(() => false)
    const token = await api.login(request)
    accessToken.value = token.accessToken
    try {
      user.value = await api.getMe()
    } catch (error) {
      clear()
      throw error
    }
  }

  // The new token carries the user's permissions as they are now; the menu, the guard and the buttons read them from
  // the user, so the user is read again with each refresh (specs/roles-and-permissions.md, 3.5, criterion 4). Not
  // awaited: a 401 to this call waits for the running refresh, which would then wait for itself. One at a time, so a
  // 401 here, which refreshes again, cannot go round for ever.
  let reloadingUser = false
  async function reloadUser() {
    if (reloadingUser) return
    reloadingUser = true
    const token = accessToken.value
    const before = user.value
    try {
      const current = await api.getMe()
      // Signed out or in as someone else meanwhile, or the password mark changed: this answer is out of date.
      if (accessToken.value === token && user.value === before) user.value = current
    } catch {
      // The user as last read stays; the next refresh tries again. The API checks every request anyway.
    } finally {
      reloadingUser = false
    }
  }

  /** A new access token from the cookie; false when the session has ended (no cookie, expired, revoked). */
  async function refresh() {
    try {
      accessToken.value = (await api.refresh()).accessToken
      if (user.value) void reloadUser()
      return true
    } catch (error) {
      if (errorStatus(error) === 401) {
        clear()
        return false
      }
      throw error
    }
  }

  /** After a reload: signs back in from the refresh-token cookie if there is a session; false if not. */
  function restoreSession() {
    restoring ??= (async () => {
      // Through refreshOnce, so a 401 elsewhere while this runs joins it instead of reusing the cookie.
      if (!(await refreshOnce(refresh))) {
        return false
      }
      // As in login: a token without its user would show the visitor as signed out while every request
      // still carries the token.
      try {
        user.value = await api.getMe()
      } catch (error) {
        clear()
        throw error
      }
      return true
    })().finally(() => {
      restoring = null
    })
    return restoring
  }

  /**
   * Signs out at the server, which revokes the refresh token (FR-A3), then here. If the server cannot be
   * told, the session is kept and the error thrown: the cookie would still sign this browser back in on
   * the next visit, so the user must know and can try again.
   *
   * A 401 has already been through the client's refresh. If that refresh was refused, the session had
   * ended (the store was cleared) and signing out is done. If it succeeded, the cookie is valid and the
   * retried call was still refused: the server did not sign out, so that is a failure like any other.
   */
  async function logout() {
    try {
      await api.logout()
    } catch (error) {
      if (errorStatus(error) !== 401 || accessToken.value !== null) {
        throw error
      }
    }
    clear()
  }

  return {
    accessToken,
    user,
    isSignedIn,
    filesEnabled,
    mustChangePassword,
    hasPermission,
    passwordChanged,
    passwordChangeRequired,
    login,
    refresh,
    restoreSession,
    logout,
    clear,
  }
})
