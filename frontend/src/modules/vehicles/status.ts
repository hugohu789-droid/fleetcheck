import type { StatusType } from '@/shared/components/StatusTag.vue'

/** How each compliance status is drawn (docs/frontend.md, Statuses and colours). */
export const complianceStatusType: Record<string, StatusType> = {
  ok: 'success',
  due_soon: 'warning',
  overdue: 'error',
  unknown: 'default',
  missing_data: 'default',
}

/**
 * How each operational status is drawn. Not green: in service says nothing about compliance, which has its
 * own tag beside it.
 */
export const operationalStatusType: Record<string, StatusType> = {
  in_service: 'info',
  off_road: 'warning',
  archived: 'default',
}
