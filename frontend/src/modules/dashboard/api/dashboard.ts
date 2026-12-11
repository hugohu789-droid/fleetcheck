import { http } from '@/shared/api/http'
import type { ApiSchema } from '@/shared/api/types'

export type Dashboard = ApiSchema<'DashboardResponse'>

/** The organisation dashboard (specs/dashboard.md, Demo v1). */
export async function getDashboard(): Promise<Dashboard> {
  const { data } = await http.get<Dashboard>('/api/dashboard')
  return data
}
