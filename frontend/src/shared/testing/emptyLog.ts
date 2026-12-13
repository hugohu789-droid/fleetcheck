import { http, HttpResponse } from 'msw'

import type { ApiSchema } from '@/shared/api/types'

/** For tests that open a vehicle's page for something else: nothing in its log. */
export const emptyLog = http.get('/api/log-entries', () =>
  HttpResponse.json<ApiSchema<'LogEntryListResponse'>>({
    items: [],
    total: 0,
    page: 1,
    pageSize: 10,
    totalAmount: 0,
    currency: 'NZD',
  }),
)
