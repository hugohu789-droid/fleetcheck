import type { FormItemRule } from 'naive-ui'

import { errorStatus, problemCode } from '@/shared/api/errors'

type Translate = (key: string, values?: Record<string, unknown>) => string

/**
 * Shows a failed write in a vehicle form (docs/frontend.md, Forms): a 400's field errors under their
 * inputs (`showServerErrors`, from `useForm`), and anything else as one message at the top: a record
 * changed since it was read (409 `row-changed`), a write the user may not make (403), a vehicle that is
 * gone (404), or no answer at all.
 */
export function writeErrorMessage(
  error: unknown,
  showServerErrors: (error: unknown) => boolean,
  t: Translate,
): string | null {
  if (showServerErrors(error)) return null
  if (problemCode(error) === 'row-changed') return t('vehicles.write.rowChanged')
  switch (errorStatus(error)) {
    case 403:
      return t('vehicles.write.forbidden')
    case 404:
      return t('vehicles.write.notFound')
    case undefined:
      return t('vehicles.write.unreachable')
    default:
      return t('vehicles.write.failed')
  }
}

const triggers = ['blur', 'input', 'change']

/** A rule from a check that returns an error message, or null when the value is fine. */
export function rule<T>(check: (value: T) => string | null): FormItemRule {
  return {
    trigger: triggers,
    validator: (_rule, value: T) => {
      const message = check(value)
      return message === null ? true : new Error(message)
    },
  }
}

/** Trimmed text of 1 to `max` characters, as the API's validators count them (UTF-16 units). */
export const requiredText = (t: Translate, max: number) =>
  rule<string>((value) => {
    const length = value.trim().length
    if (length === 0) return t('vehicles.write.required')
    return length <= max ? null : t('vehicles.write.tooLong', { max })
  })

/** Optional trimmed text of at most `max` characters. */
export const optionalText = (t: Translate, max: number) =>
  rule<string>((value) =>
    value.trim().length <= max ? null : t('vehicles.write.tooLong', { max }),
  )

/** A whole number from `min` to `max`, or none. */
export const optionalWholeNumber = (t: Translate, min: number, max: () => number) =>
  rule<number | null>((value) =>
    value === null ||
    value === undefined ||
    (Number.isInteger(value) && value >= min && value <= max())
      ? null
      : t('vehicles.write.range', { min, max: max() }),
  )

/** A whole number from `min` to `max`, required. */
export const wholeNumber = (t: Translate, min: number, max: () => number) =>
  rule<number | null>((value) => {
    if (value === null || value === undefined) return t('vehicles.write.required')
    return Number.isInteger(value) && value >= min && value <= max()
      ? null
      : t('vehicles.write.range', { min, max: max() })
  })

/** A choice or a date, required. */
export const chosen = (t: Translate) =>
  rule<string | null>((value) => (value ? null : t('vehicles.write.required')))

/** Text sent to the API: trimmed, and null when blank (specs/vehicles.md, part 2). */
export const optional = (value: string) => (value.trim() === '' ? null : value.trim())
