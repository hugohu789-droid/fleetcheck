import { errorStatus, problemCode } from '@/shared/api/errors'

type Translate = (key: string) => string

/** The message for a refused write with no field to show it under. */
export function logEntryError(error: unknown, t: Translate): string {
  if (problemCode(error) === 'row-changed') return t('logEntries.errors.rowChanged')
  switch (errorStatus(error)) {
    case 403:
      return t('logEntries.errors.forbidden')
    case 404:
      return t('logEntries.errors.notFound')
    case undefined:
      return t('logEntries.errors.unreachable')
    default:
      return t('logEntries.errors.failed')
  }
}

/** The list shows something out of date: changed by someone else, gone, or past the time to change it. */
export function isStale(error: unknown): boolean {
  return problemCode(error) === 'row-changed' || [403, 404].includes(errorStatus(error) ?? 0)
}
