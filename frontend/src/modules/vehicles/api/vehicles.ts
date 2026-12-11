import { http } from '@/shared/api/http'

import type {
  AddComplianceRecordRequest,
  AddOdometerReadingRequest,
  ChangeVehicleStatusRequest,
  CreateVehicleRequest,
  UpdateVehicleRequest,
  Vehicle,
  VehicleList,
  VehicleListQuery,
} from '../types'

/** The organisation's vehicles, one page (specs/vehicles.md, Demo v1, part 1). */
export async function listVehicles(query: VehicleListQuery): Promise<VehicleList> {
  const { data } = await http.get<VehicleList>('/api/vehicles', { params: query })
  return data
}

/** One vehicle with its records and readings. */
export async function getVehicle(vehicleId: string): Promise<Vehicle> {
  const { data } = await http.get<Vehicle>(`/api/vehicles/${encodeURIComponent(vehicleId)}`)
  return data
}

const path = (vehicleId: string) => `/api/vehicles/${encodeURIComponent(vehicleId)}`

// The writes of specs/vehicles.md, Demo v1, part 2. Each answers the vehicle as it is now.

export async function createVehicle(body: CreateVehicleRequest): Promise<Vehicle> {
  const { data } = await http.post<Vehicle>('/api/vehicles', body)
  return data
}

export async function updateVehicle(
  vehicleId: string,
  body: UpdateVehicleRequest,
): Promise<Vehicle> {
  const { data } = await http.put<Vehicle>(path(vehicleId), body)
  return data
}

export async function changeVehicleStatus(
  vehicleId: string,
  body: ChangeVehicleStatusRequest,
): Promise<Vehicle> {
  const { data } = await http.post<Vehicle>(`${path(vehicleId)}/status`, body)
  return data
}

export async function addComplianceRecord(
  vehicleId: string,
  body: AddComplianceRecordRequest,
): Promise<Vehicle> {
  const { data } = await http.post<Vehicle>(`${path(vehicleId)}/records`, body)
  return data
}

export async function addOdometerReading(
  vehicleId: string,
  body: AddOdometerReadingRequest,
): Promise<Vehicle> {
  const { data } = await http.post<Vehicle>(`${path(vehicleId)}/odometer-readings`, body)
  return data
}
