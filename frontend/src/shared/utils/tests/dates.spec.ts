import { afterEach, describe, expect, it, vi } from 'vitest'

import { formatDate, formatDateTime, isAfterToday, setOrganisationTimeZone, today } from '../dates'

describe('formatDate (docs/frontend.md, Dates)', () => {
  it('shows a calendar date as day, short month and year', () => {
    expect(formatDate('2026-11-01')).toBe('1 Nov 2026')
  })

  it('shows the same day whatever the browser time zone, at the start and end of a year', () => {
    // Built in UTC, so a zone behind UTC does not show the day before.
    const own = process.env.TZ
    try {
      for (const zone of ['America/Los_Angeles', 'UTC', 'Pacific/Auckland']) {
        process.env.TZ = zone
        expect(new Intl.DateTimeFormat().resolvedOptions().timeZone).toBe(zone)
        expect(formatDate('2027-01-01')).toBe('1 Jan 2027')
        expect(formatDate('2026-12-31')).toBe('31 Dec 2026')
      }
    } finally {
      if (own === undefined) delete process.env.TZ
      else process.env.TZ = own
    }
  })

  it('shows anything that is not YYYY-MM-DD as it came', () => {
    expect(formatDate('soon')).toBe('soon')
  })
})

describe('formatDateTime (docs/frontend.md, Dates)', () => {
  it('shows an event time to the second in New Zealand time, summer and winter', () => {
    // NZDT is UTC+13 in December, NZST UTC+12 in June: the day moves forward across midnight.
    expect(formatDateTime('2026-12-01T22:30:05Z')).toBe('2 Dec 2026, 11:30:05 am')
    expect(formatDateTime('2026-06-30T12:15:00Z')).toBe('1 Jul 2026, 12:15:00 am')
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

describe("the organisation's time zone", () => {
  afterEach(() => {
    setOrganisationTimeZone(null)
    vi.useRealTimers()
  })

  it('is used for today and for event times, and Auckland without one', () => {
    // 10:30 pm on 13 December in Sydney, when it is 14 December in Auckland.
    vi.useFakeTimers({ now: new Date('2026-12-13T11:30:00Z') })
    setOrganisationTimeZone('Australia/Sydney')
    expect(today()).toBe('2026-12-13')
    expect(isAfterToday(new Date(2026, 11, 14).getTime())).toBe(true)
    expect(formatDateTime('2026-12-13T11:30:00Z')).toBe('13 Dec 2026, 10:30:00 pm')

    setOrganisationTimeZone(null)
    expect(today()).toBe('2026-12-14')
  })
})

describe('isAfterToday', () => {
  afterEach(() => vi.useRealTimers())

  it('goes by the date in Auckland, not by the clock of a browser that is still on the day before', () => {
    // 14 December, 1 am in Auckland; in UTC and west of it still the 13th.
    vi.useFakeTimers({ now: new Date('2026-12-13T12:00:00Z') })
    expect(isAfterToday(new Date(2026, 11, 14).getTime())).toBe(false)
    expect(isAfterToday(new Date(2026, 11, 15).getTime())).toBe(true)
  })
})
