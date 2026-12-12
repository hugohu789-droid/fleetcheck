import { errorStatus, problemCode } from '@/shared/api/errors'

type Translate = (key: string, values?: Record<string, unknown>) => string

/**
 * The message for a refused user write (specs/users.md) that has no field to show it under: a stale version, the
 * last active Org Admin, disabling or resetting oneself, a shared account, a user no longer there, or no answer.
 */
export function userWriteError(error: unknown, t: Translate): string {
  switch (problemCode(error)) {
    case 'row-changed':
      return t('users.errors.rowChanged')
    case 'last-org-admin':
      return t('users.errors.lastAdmin')
    case 'self-change':
      return t('users.errors.self')
  }
  switch (errorStatus(error)) {
    case 403:
      return t('users.errors.shared')
    case 404:
      return t('users.errors.notFound')
    case undefined:
      return t('users.errors.unreachable')
    default:
      return t('users.errors.failed')
  }
}
