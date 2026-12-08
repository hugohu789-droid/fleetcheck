import { http } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'

export type ChangePasswordRequest = ApiSchema<'ChangePasswordRequest'>

/**
 * POST /api/auth/change-password (FR-A3): 204 on success, when every other session of the account is
 * signed out and this one stays signed in. 400 names the field (a wrong current password included),
 * 403 for a shared account, 429 over the rate limit.
 */
export async function changePassword(request: ChangePasswordRequest): Promise<void> {
  await http.post('/api/auth/change-password', request)
}
