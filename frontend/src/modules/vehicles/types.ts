import type { ApiSchema } from '@/shared/api/types'

/** The vehicle types come from the API contract (docs/frontend.md); the code unions narrow its strings. */
export type VehicleSummary = ApiSchema<'VehicleSummaryResponse'>
export type Vehicle = ApiSchema<'VehicleResponse'>
export type ComplianceRecord = ApiSchema<'ComplianceRecordResponse'>
export type OdometerReading = ApiSchema<'OdometerReadingResponse'>
export type DueItem = ApiSchema<'DueItemResponse'>
export type VehicleList = ApiSchema<'PagedResponseOfVehicleSummaryResponse'>
export type CreateVehicleRequest = ApiSchema<'CreateVehicleRequest'>
export type UpdateVehicleRequest = ApiSchema<'UpdateVehicleRequest'>
export type ChangeVehicleStatusRequest = ApiSchema<'ChangeVehicleStatusRequest'>
export type AddComplianceRecordRequest = ApiSchema<'AddComplianceRecordRequest'>
export type AddRecordCostRequest = ApiSchema<'AddRecordCostRequest'>
export type AddOdometerReadingRequest = ApiSchema<'AddOdometerReadingRequest'>

/** The codes the API sends (specs/vehicles.md, Demo v1). */
export const operationalStatuses = ['in_service', 'off_road', 'archived'] as const
export type OperationalStatus = (typeof operationalStatuses)[number]

/** A new vehicle starts in service or off the road; it is archived later (specs/vehicles.md, part 2). */
export const startStatuses = [
  'in_service',
  'off_road',
] as const satisfies readonly OperationalStatus[]

export const jurisdictions = ['NZ', 'AU-NSW'] as const
export const vehicleUses = ['private', 'rental', 'commercial'] as const
export const fuelTypes = ['petrol', 'diesel', 'electric', 'hybrid', 'other'] as const
export const obligationCodes = ['wof', 'cof', 'rego', 'ruc'] as const
export type ObligationCode = (typeof obligationCodes)[number]

/** Only an inspection has a result; registration and RUC are bought ("Vehicle log", task 1). */
export const inspections: readonly string[] = ['wof', 'cof'] satisfies readonly ObligationCode[]
export const inspectionResults = ['passed', 'failed'] as const

/**
 * The limits of the API's validators (specs/vehicles.md, Demo v1, Data), mirrored by the forms
 * (docs/frontend.md, Forms).
 */
export const limits = {
  plate: 10,
  vin: 17,
  makeModel: 50,
  minYear: 1900,
  maxGvmKg: 100_000,
  certificateNumber: 50,
  notes: 1000,
  failureReason: 1000,
  placeName: 100,
  placeAddress: 200,
  maxReadingKm: 2_000_000,
} as const

/** A reading older than this is called old beside a distance limit. Our own choice, not a rule (Hugo, 2026-12-14): five readings a month apart are usual. */
export const oldReadingDays = 30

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
  assignedToMe?: true
  /** `plate`, `nextDueDate` or `complianceStatus`, with `-` for descending. */
  sort?: string
}
