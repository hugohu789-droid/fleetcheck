import type { ApiSchema } from '@/shared/api/types'

/** The driver types come from the API contract (specs/vehicles.md, "Drivers and assignments"). */
export type Driver = ApiSchema<'DriverResponse'>
export type DriverLicence = ApiSchema<'DriverLicenceResponse'>
export type MyLicence = ApiSchema<'MyLicenceResponse'>
export type DriverDetail = ApiSchema<'DriverDetailResponse'>
export type VehicleAssignment = ApiSchema<'VehicleAssignmentResponse'>
export type DriverList = ApiSchema<'PagedResponseOfDriverResponse'>
export type AssignVehicleRequest = ApiSchema<'AssignVehicleRequest'>

export const driverStatuses = ['active', 'archived'] as const

/** The API's limit of a name (Domain, `Driver`). */
export const nameMaxLength = 100

/** The query of `GET /api/drivers`. */
export interface DriverListQuery {
  page: number
  pageSize: number
  search?: string
  status?: string
  licenceStatus?: string
  sort?: string
}
