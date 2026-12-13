import { http } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'
import type { Choice } from '@/shared/composables/useChoices'

import type {
  CreateLogEntryRequest,
  LogEntry,
  LogEntryList,
  LogEntryQuery,
  UpdateLogEntryRequest,
} from '../types'

const path = (id: string) => `/api/log-entries/${encodeURIComponent(id)}`

/** One page of the entries the user may see, and the total of all that match. */
export async function listLogEntries(query: LogEntryQuery): Promise<LogEntryList> {
  const { data } = await http.get<LogEntryList>('/api/log-entries', { params: query })
  return data
}

export async function createLogEntry(body: CreateLogEntryRequest): Promise<LogEntry> {
  const { data } = await http.post<LogEntry>('/api/log-entries', body)
  return data
}

export async function updateLogEntry(id: string, body: UpdateLogEntryRequest): Promise<LogEntry> {
  const { data } = await http.put<LogEntry>(path(id), body)
  return data
}

export async function removeLogEntry(entry: LogEntry): Promise<void> {
  await http.post(`${path(entry.id)}/remove`, { rowVersion: entry.rowVersion })
}

/** The vehicles to filter by: those the user sees, found by plate, make or model. */
export async function findVehicles(search: string): Promise<Choice[]> {
  const { data } = await http.get<ApiSchema<'PagedResponseOfVehicleSummaryResponse'>>(
    '/api/vehicles',
    { params: { page: 1, pageSize: 20, search: search || undefined } },
  )
  return data.items.map((v) => ({ value: v.id, label: `${v.plate} · ${v.make} ${v.model}` }))
}

/** The plate of the vehicle a shared or bookmarked address filters by. */
export async function getPlate(vehicleId: string): Promise<string> {
  const { data } = await http.get<ApiSchema<'VehicleResponse'>>(
    `/api/vehicles/${encodeURIComponent(vehicleId)}`,
  )
  return data.plate
}
