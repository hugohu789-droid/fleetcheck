import { http, HttpResponse } from 'msw'

import type { ApiSchema } from '@/shared/api/types'

export const mockHealth: ApiSchema<'HealthDto'> = {
  status: 'ok',
  version: '0.0.0-mock',
  database: 'up',
}

export const healthHandlers = [http.get('/api/health', () => HttpResponse.json(mockHealth))]
