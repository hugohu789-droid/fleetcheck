import type { FormItemRule } from 'naive-ui'

import { errorStatus, problemCode } from '@/shared/api/errors'

type Translate = (key: string, values?: Record<string, unknown>) => string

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

/** Trimmed text of 1 to `max` characters, as the API counts them. */
export const requiredText = (t: Translate, max: number) =>
  rule<string>((value) => {
    const length = value.trim().length
    if (length === 0) return t('organisations.write.required')
    return length <= max ? null : t('organisations.write.tooLong', { max })
  })

/** Optional trimmed text of at most `max` characters. */
export const optionalText = (t: Translate, max: number) =>
  rule<string>((value) =>
    value.trim().length <= max ? null : t('organisations.write.tooLong', { max }),
  )

/** The shape the API checks: one '@' with text on both sides, no spaces, at most `max` characters. */
export const email = (t: Translate, max: number) =>
  rule<string>((value) => {
    const text = value.trim()
    if (text === '') return t('organisations.write.required')
    const at = text.indexOf('@')
    const valid =
      text.length <= max &&
      !/\s/.test(text) &&
      at > 0 &&
      at === text.lastIndexOf('@') &&
      at < text.length - 1
    return valid ? null : t('organisations.write.email')
  })

/** A choice, required. */
export const chosen = (t: Translate) =>
  rule<string | null>((value) => (value ? null : t('organisations.write.required')))

/** Text sent to the API: trimmed, and null when blank. */
export const optional = (value: string) => (value.trim() === '' ? null : value.trim())

/**
 * Shows a failed write (docs/frontend.md, Forms): a 400's field errors under their inputs
 * (`showServerErrors`), anything else as one message at the top.
 */
export function writeErrorMessage(
  error: unknown,
  showServerErrors: (error: unknown) => boolean,
  t: Translate,
): string | null {
  if (showServerErrors(error)) return null
  if (problemCode(error) === 'row-changed') return t('organisations.write.rowChanged')
  switch (errorStatus(error)) {
    case 403:
      return t('organisations.write.forbidden')
    case 404:
      return t('organisations.write.notFound')
    case undefined:
      return t('organisations.write.unreachable')
    default:
      return t('organisations.write.failed')
  }
}
