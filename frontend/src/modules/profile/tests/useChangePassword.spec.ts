import { expect, it, vi } from 'vitest'

import { changePassword } from '../api/profile'
import { useChangePassword } from '../composables/useChangePassword'

vi.mock('../api/profile', () => ({ changePassword: vi.fn() }))

it('is saving while the request runs, and no longer after it fails, which the form gets to show', async () => {
  let fail: (error: Error) => void = () => {}
  vi.mocked(changePassword).mockReturnValue(new Promise((_, reject) => (fail = reject)))
  const { saving, change } = useChangePassword()
  const request = { currentPassword: 'old', newPassword: 'new' }

  const changed = change(request)
  expect(saving.value).toBe(true)
  expect(changePassword).toHaveBeenCalledWith(request)
  fail(new Error('refused'))

  await expect(changed).rejects.toThrow('refused')
  expect(saving.value).toBe(false)
})
