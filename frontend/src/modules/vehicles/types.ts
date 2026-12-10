import type { ApiSchema } from '@/shared/api/types'

/** The vehicle types come from the API contract (docs/frontend.md); the code unions narrow its strings. */
export type VehicleSummary = ApiSchema<'VehicleSummaryResponse'>
export type Vehicle = ApiSchema<'VehicleResponse'>
export type ComplianceRecord = ApiSchema<'ComplianceRecordResponse'>
export type OdometerReading = ApiSchema<'OdometerReadingResponse'>
export type DueItem = ApiSchema<'DueItemResponse'>
export type VehicleList = ApiSchema<'PagedResponseOfVehicleSummaryResponse'>

/** The codes the API sends (specs/vehicles.md, Demo v1). */
export const operationalStatuses = ['in_service', 'off_road', 'archived'] as const
export type OperationalStatus = (typeof operationalStatuses)[number]

export const complianceStatuses = ['ok', 'due_soon', 'overdue', 'unknown'] as const
export type ComplianceStatus = (typeof complianceStatuses)[number]

/** The query of `GET /api/vehicles`. */
export interface VehicleListQuery {
  page: number
  pageSize: number
  search?: string
  operationalStatus?: string
  complianceStatus?: string
  notRoadLegal?: true
  /** `plate`, `nextDueDate` or `complianceStatus`, with `-` for descending. */
  sort?: string
}
