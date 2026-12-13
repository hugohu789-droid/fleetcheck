import { ref } from 'vue'

import { useTable } from '@/shared/composables/useTable'

import { listLogEntries } from '../api/logEntries'
import type { LogEntry, Menu } from '../types'

const filters = ['vehicleId', 'type', 'from', 'to', 'paymentMethod'] as const

/** The Costs or Maintenance page's list, with its state in the URL, and the total of everything the filters match. */
export function useLogEntries(menu: Menu) {
  const totalAmount = ref(0)
  const currency = ref('NZD')
  // As in useTable: only the latest request's total is shown.
  let latest = 0

  const table = useTable<LogEntry, (typeof filters)[number]>({
    defaultSort: '-date',
    filters,
    load: async ({ page, pageSize, sort, filters }) => {
      const request = ++latest
      const list = await listLogEntries({ menu, page, pageSize, sort, ...filters })
      if (request === latest) {
        totalAmount.value = Number(list.totalAmount)
        currency.value = list.currency
      }
      return { items: list.items, total: Number(list.total) }
    },
  })
  return { ...table, totalAmount, currency }
}
