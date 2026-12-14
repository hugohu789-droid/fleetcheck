import type { LogEntry } from '../types'

// The log entry answers as the real API shapes them (docs/frontend.md, Tests).
export const entryId = (n: number) => `01937000-0000-7000-8000-${String(n).padStart(12, '0')}`
export const kft101 = { id: entryId(501), plate: 'KFT101' }

export function logEntry(overrides: Partial<LogEntry> = {}): LogEntry {
  return {
    id: entryId(1),
    vehicle: kft101,
    type: 'fuel',
    date: '2026-12-10',
    amount: 90.5,
    gstAmount: 11.8,
    currency: 'NZD',
    paymentMethod: 'personal',
    supplier: 'BP Albany',
    odometerKm: 409350,
    notes: null,
    litres: 40.123,
    isFullTank: true,
    kwh: null,
    chargingPlace: null,
    description: null,
    nextServiceDate: null,
    nextServiceKm: null,
    title: null,
    obligationCode: null,
    addedBy: { id: 'u1', displayName: 'Oscar User' },
    addedAt: '2026-12-11T20:05:07Z',
    canChange: true,
    files: [],
    rowVersion: 5,
    ...overrides,
  }
}

export const entryList = (items: LogEntry[], total = items.length) => ({
  items,
  total,
  page: 1,
  pageSize: 20,
  totalAmount: items.reduce((sum, e) => sum + Number(e.amount ?? 0), 0),
  currency: 'NZD',
})
