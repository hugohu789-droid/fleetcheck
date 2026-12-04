import { defineStore } from 'pinia'
import { computed, ref } from 'vue'

import { errorStatus } from '@/shared/api/errors'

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

  const isSignedIn = computed(() => user.value !== null)
  const permissions = computed(() => new Set(user.value?.permissions ?? []))

  function hasPermission(code: string) {
    return permissions.value.has(code)
  }

  function clear() {
    accessToken.value = null
    user.value = null
  }

  /** Signs in; throws the API error (401 wrong credentials, 400 invalid input) for the page to show. */
  async function login(request: LoginRequest) {
    const token = await api.login(request)
    accessToken.value = token.accessToken
    try {
      user.value = await api.getMe()
    } catch (error) {
      clear()
      throw error
    }
  }

  /** A new access token from the cookie; false when the session has ended (no cookie, expired, revoked). */
  async function refresh() {
    try {
      accessToken.value = (await api.refresh()).accessToken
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
  async function restoreSession() {
    if (!(await refresh())) {
      return false
    }
    user.value = await api.getMe()
    return true
  }

  /** Signs out on the server too; the local session ends even if that call fails. */
  async function logout() {
    try {
      await api.logout()
    } finally {
      clear()
    }
  }

  return {
    accessToken,
    user,
    isSignedIn,
    hasPermission,
    login,
    refresh,
    restoreSession,
    logout,
    clear,
  }
})
