import { AxiosError } from 'axios'

/** The HTTP status of a failed API call, or undefined when no response came (network, timeout). */
export function errorStatus(error: unknown): number | undefined {
  return error instanceof AxiosError ? error.response?.status : undefined
}

/**
 * The field errors of a 400 problem details response (`errors`, keyed by field name), with the first
 * message for each field; empty for anything else (docs/frontend.md, Forms).
 */
export function fieldErrors(error: unknown): Record<string, string> {
  const errors: unknown = error instanceof AxiosError ? error.response?.data?.errors : undefined
  if (errorStatus(error) !== 400 || typeof errors !== 'object' || errors === null) {
    return {}
  }
  return Object.fromEntries(
    Object.entries(errors).map(([field, messages]) => [
      field,
      String(Array.isArray(messages) ? messages[0] : messages),
    ]),
  )
}

/**
 * The problem `type` of a refusal the screens tell apart (`urn:fleetcheck:problem:<code>`,
 * docs/frontend.md), as its code: `row-changed` for a record changed since it was read. Undefined for
 * any other error.
 */
export function problemCode(error: unknown): string | undefined {
  const type: unknown = error instanceof AxiosError ? error.response?.data?.type : undefined
  const prefix = 'urn:fleetcheck:problem:'
  return typeof type === 'string' && type.startsWith(prefix) ? type.slice(prefix.length) : undefined
}
