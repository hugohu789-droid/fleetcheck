import { http } from '@/shared/api/http'

import type { Vehicle, VehicleList, VehicleListQuery } from '../types'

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
