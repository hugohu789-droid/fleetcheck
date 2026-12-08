import { ref } from 'vue'

import { changePassword, type ChangePasswordRequest } from '../api/profile'

/** Changes the signed-in account's password (FR-A3); `saving` is true while the request runs. */
export function useChangePassword() {
  const saving = ref(false)

  /** Throws the API error for the form to show (docs/frontend.md, Forms). */
  async function change(request: ChangePasswordRequest) {
    saving.value = true
    try {
      await changePassword(request)
    } finally {
      saving.value = false
    }
  }

  return { saving, change }
}
