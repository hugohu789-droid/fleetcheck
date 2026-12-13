import { errorStatus, problemCode } from '@/shared/api/errors'

type Translate = (key: string) => string

/** The message for a refused driver or assignment write with no field to show it under (specs/vehicles.md, FR-V4). */
export function driverWriteError(error: unknown, t: Translate): string {
  switch (problemCode(error)) {
    case 'row-changed':
      return t('drivers.errors.rowChanged')
    case 'already-assigned':
      return t('drivers.errors.alreadyAssigned')
  }
  switch (errorStatus(error)) {
    case 403:
      return t('drivers.errors.forbidden')
    case 404:
      return t('drivers.errors.notFound')
    case undefined:
      return t('drivers.errors.unreachable')
    default:
      return t('drivers.errors.failed')
  }
}

/** What the page shows is out of date: changed by someone else, or gone. The page reads it again. */
export function isStale(error: unknown): boolean {
  return problemCode(error) !== undefined || errorStatus(error) === 404
}
