import { http } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'

export type Health = ApiSchema<'HealthDto'>

/** GET /api/health: API version and database status. */
export async function getHealth(): Promise<Health> {
  const { data } = await http.get<Health>('/api/health')
  return data
}
