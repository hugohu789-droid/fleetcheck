import { formatDate } from '@/shared/utils/dates'

type Translate = (key: string, values?: Record<string, unknown>) => string

/** A distance in whole kilometres, grouped ("412,000 km"). The contract types integers as number or string. */
export function formatKm(t: Translate, value: number | string): string {
  return t('vehicles.km', { value: new Intl.NumberFormat('en-NZ').format(Number(value)) })
}

/** When a due item falls due: its date, or the odometer reading it falls due at. */
export function formatDue(
  t: Translate,
  due: { dueDate?: string | null; dueOdometerKm?: number | string | null },
): string {
  if (due.dueDate) return formatDate(due.dueDate)
  if (due.dueOdometerKm !== null && due.dueOdometerKm !== undefined)
    return formatKm(t, due.dueOdometerKm)
  return ''
}
