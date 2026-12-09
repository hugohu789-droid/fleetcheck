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
