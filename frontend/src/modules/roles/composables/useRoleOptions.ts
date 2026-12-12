import { ref, shallowRef } from 'vue'

import { listRoles } from '../api/roles'
import type { Role } from '../types'

/**
 * The organisation's roles to choose from, for the users page. A read that fails keeps the roles read before, and
 * `failed` says so.
 */
export function useRoleOptions() {
  const roles = shallowRef<Role[]>([])
  const failed = ref(false)

  async function reload() {
    try {
      roles.value = await listRoles()
      failed.value = false
    } catch {
      failed.value = true
    }
  }

  return { roles, failed, reload }
}
