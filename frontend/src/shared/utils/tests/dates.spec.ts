import { describe, expect, it } from 'vitest'

import { formatDate } from '../dates'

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
