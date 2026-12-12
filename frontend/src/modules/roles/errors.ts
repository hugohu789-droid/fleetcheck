import { errorStatus, problemCode } from '@/shared/api/errors'

type Translate = (key: string) => string

/** The message for a refused role write (specs/roles-and-permissions.md, 3.5) that has no field to show it under. */
export function roleWriteError(error: unknown, t: Translate): string {
  switch (problemCode(error)) {
    case 'row-changed':
      return t('roles.errors.rowChanged')
    case 'role-in-use':
      return t('roles.errors.inUse')
    case 'protected-role':
      return t('roles.errors.protected')
  }
  switch (errorStatus(error)) {
    case 403:
      return t('roles.errors.locked')
    case 404:
      return t('roles.errors.notFound')
    case undefined:
      return t('roles.errors.unreachable')
    default:
      return t('roles.errors.failed')
  }
}
