/**
 * Display text for a calendar date sent as `YYYY-MM-DD` (docs/frontend.md, Dates). The date is built and
 * shown in UTC, so it is the same day in every browser time zone: `2026-11-01` is 1 November everywhere.
 * Pages never format dates themselves.
 */
export function formatDate(date: string, locale = 'en-NZ'): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(date)
  if (!match) {
    return date
  }
  const [, year, month, day] = match.map(Number) as [number, number, number, number]
  return new Intl.DateTimeFormat(locale, {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  }).format(new Date(Date.UTC(year, month - 1, day)))
}

/** Both shared test organisations' time zone; also used where no organisation is signed in (the Super Admin). */
const defaultTimeZone = 'Pacific/Auckland'
let organisationTimeZone = defaultTimeZone

/** Set by the auth store from the signed-in user's organisation; null for none. */
export function setOrganisationTimeZone(timeZone: string | null | undefined) {
  organisationTimeZone = timeZone ?? defaultTimeZone
}

/**
 * Display text for an event time sent as an ISO 8601 UTC string (docs/frontend.md, Dates), to the second, in
 * the organisation's time zone.
 */
export function formatDateTime(
  instant: string,
  timeZone = organisationTimeZone,
  locale = 'en-NZ',
): string {
  const date = new Date(instant)
  if (Number.isNaN(date.getTime())) {
    return instant
  }
  return new Intl.DateTimeFormat(locale, {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
    second: '2-digit',
    timeZone,
  }).format(date)
}

/** Today's calendar date as `YYYY-MM-DD` in the organisation's time zone. `now` is for tests. */
export function today(timeZone = organisationTimeZone, now: Date = new Date()): string {
  // en-CA writes dates as YYYY-MM-DD.
  return new Intl.DateTimeFormat('en-CA', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(now)
}

/** A date picker's day as `YYYY-MM-DD`: the picker gives it as its midnight in the browser's time zone. */
export function pickedDay(day: number): string {
  const date = new Date(day)
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

/**
 * Whether a date picker's day is after `today()`, for a date that cannot be in the future. Compared with the clock
 * instead, today would be refused for part of the day in a browser west of the organisation.
 */
export const isAfterToday = (day: number): boolean => pickedDay(day) > today()
