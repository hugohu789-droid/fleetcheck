import { describe, expect, it } from 'vitest'

import { formatDate, formatDateTime, today } from '../dates'

describe('formatDate (docs/frontend.md, Dates)', () => {
  it('shows a calendar date as day, short month and year', () => {
    expect(formatDate('2026-11-01')).toBe('1 Nov 2026')
  })

  it('shows the same day whatever the browser time zone, at the start and end of a year', () => {
    // Built in UTC, so a zone behind UTC does not show the day before.
    expect(formatDate('2027-01-01')).toBe('1 Jan 2027')
    expect(formatDate('2026-12-31')).toBe('31 Dec 2026')
  })

  it('shows anything that is not YYYY-MM-DD as it came', () => {
    expect(formatDate('soon')).toBe('soon')
  })
})

describe('formatDateTime (docs/frontend.md, Dates)', () => {
  it('shows an event time in New Zealand time, summer and winter', () => {
    // NZDT is UTC+13 in December, NZST UTC+12 in June: the day moves forward across midnight.
    expect(formatDateTime('2026-12-01T22:30:00Z')).toBe('2 Dec 2026, 11:30 am')
    expect(formatDateTime('2026-06-30T12:15:00Z')).toBe('1 Jul 2026, 12:15 am')
  })

  it('shows anything that is not a time as it came', () => {
    expect(formatDateTime('later')).toBe('later')
  })
})

describe('today', () => {
  it('is the date in Auckland, which is ahead of UTC', () => {
    // 11:30 UTC on 31 December is already 1 January in Auckland (NZDT, UTC+13).
    expect(today('Pacific/Auckland', new Date('2026-12-31T11:30:00Z'))).toBe('2027-01-01')
    expect(today('Pacific/Auckland', new Date('2026-12-31T10:59:00Z'))).toBe('2026-12-31')
  })
})
