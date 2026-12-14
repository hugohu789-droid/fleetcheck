import { http } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'
import type { Choice } from '@/shared/composables/useChoices'

import type {
  AssignVehicleRequest,
  Driver,
  DriverDetail,
  DriverList,
  DriverListQuery,
  MyLicence,
  VehicleAssignment,
} from '../types'

const one = (driverId: string) => `/api/drivers/${encodeURIComponent(driverId)}`
type RowVersion = DriverDetail['rowVersion']

export async function listDrivers(query: DriverListQuery): Promise<DriverList> {
  return (await http.get<DriverList>('/api/drivers', { params: query })).data
}

export async function getDriver(driverId: string): Promise<DriverDetail> {
  return (await http.get<DriverDetail>(one(driverId))).data
}

export async function createDriver(name: string): Promise<DriverDetail> {
  return (await http.post<DriverDetail>('/api/drivers', { name })).data
}

export async function renameDriver(driverId: string, name: string, rowVersion: RowVersion) {
  return (await http.put<DriverDetail>(one(driverId), { name, rowVersion })).data
}

/** Links the driver to a user, or with null unlinks them. */
export async function linkDriver(driverId: string, userId: string | null, rowVersion: RowVersion) {
  return (await http.put<DriverDetail>(`${one(driverId)}/user`, { userId, rowVersion })).data
}

/** The day the driver's licence expires; null clears it. */
export async function setDriverLicence(
  driverId: string,
  expiresOn: string | null,
  rowVersion: RowVersion,
) {
  return (await http.put<DriverDetail>(`${one(driverId)}/licence`, { expiresOn, rowVersion })).data
}

// The signed-in user's own, as the driver linked to them; 404 when there is none.
const myLicence = '/api/auth/me/licence'

export async function getMyLicence(): Promise<MyLicence> {
  return (await http.get<MyLicence>(myLicence)).data
}

export async function setMyLicence(expiresOn: string | null, rowVersion: MyLicence['rowVersion']) {
  return (await http.put<MyLicence>(myLicence, { expiresOn, rowVersion })).data
}

export async function archiveDriver(driverId: string, rowVersion: RowVersion) {
  return (await http.post<DriverDetail>(`${one(driverId)}/archive`, { rowVersion })).data
}

export async function restoreDriver(driverId: string, rowVersion: RowVersion) {
  return (await http.post<DriverDetail>(`${one(driverId)}/restore`, { rowVersion })).data
}

export async function listVehicleAssignments(vehicleId: string): Promise<VehicleAssignment[]> {
  const path = `/api/vehicles/${encodeURIComponent(vehicleId)}/assignments`
  return (await http.get<VehicleAssignment[]>(path)).data
}

export async function assignVehicle(request: AssignVehicleRequest): Promise<VehicleAssignment> {
  return (await http.post<VehicleAssignment>('/api/vehicle-assignments', request)).data
}

export async function endAssignment(
  assignmentId: string,
  endDate: string | null,
): Promise<VehicleAssignment> {
  const path = `/api/vehicle-assignments/${encodeURIComponent(assignmentId)}/end`
  return (await http.post<VehicleAssignment>(path, { endDate })).data
}

/** The signed-in user returns a vehicle assigned to them, today, with its last reading if given. */
export async function returnVehicle(assignmentId: string, readingKm: number | null) {
  const path = `/api/vehicle-assignments/${encodeURIComponent(assignmentId)}/return`
  await http.post(path, { readingKm })
}

// The choices of the forms: the first matches of a search. Read here rather than through the vehicles module, since the
// vehicle page uses this module and two modules may not import each other.
const firstPage = { page: 1, pageSize: 20 }

export async function findDrivers(search: string): Promise<Driver[]> {
  return (await listDrivers({ ...firstPage, search: search || undefined })).items
}

export async function findVehicles(search: string): Promise<Choice[]> {
  const { data } = await http.get<ApiSchema<'PagedResponseOfVehicleSummaryResponse'>>(
    '/api/vehicles',
    { params: { ...firstPage, search: search || undefined } },
  )
  return data.items.map((v) => ({ value: v.id, label: `${v.plate} · ${v.make} ${v.model}` }))
}

export async function findUsers(search: string): Promise<Choice[]> {
  const { data } = await http.get<ApiSchema<'PagedResponseOfUserResponse'>>('/api/users', {
    params: { ...firstPage, status: 'active', search: search || undefined },
  })
  return data.items.map((u) => ({ value: u.id, label: `${u.displayName} (${u.email})` }))
}
