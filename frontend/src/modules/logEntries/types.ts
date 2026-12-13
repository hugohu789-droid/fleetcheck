import type { ApiSchema } from '@/shared/api/types'

/** The log entry types come from the API contract (specs/maintenance-and-usage.md, "Vehicle log", task 2). */
export type LogEntry = ApiSchema<'LogEntryResponse'>
export type LogEntryList = ApiSchema<'LogEntryListResponse'>
export type CreateLogEntryRequest = ApiSchema<'CreateLogEntryRequest'>
export type UpdateLogEntryRequest = ApiSchema<'UpdateLogEntryRequest'>

/** The types under Maintenance; the others are under Costs. `compliance` is made with its record, never by hand. */
export const maintenanceTypes = ['service', 'repair', 'tyres'] as const
export const costTypes = [
  'fuel',
  'charging',
  'tolls',
  'parking',
  'insurance',
  'cleaning',
  'other',
] as const
export type Menu = 'costs' | 'maintenance'

export const paymentMethods = ['company', 'personal'] as const
export const chargingPlaces = ['home', 'work', 'public'] as const

/** The limits of the API's rules (Domain, `LogEntryDetails`), mirrored by the form. */
export const limits = {
  amount: 9_999_999.99,
  quantity: 10_000,
  readingKm: 2_000_000,
  supplier: 100,
  title: 100,
  description: 1000,
  notes: 1000,
} as const

/** The query of `GET /api/log-entries`. */
export interface LogEntryQuery {
  page: number
  pageSize: number
  menu?: Menu
  vehicleId?: string
  type?: string
  from?: string
  to?: string
  paymentMethod?: string
  /** `date` or `amount`, with `-` for descending. */
  sort?: string
}
