import type { StatusType } from '@/shared/components/StatusTag.vue'

/** How each priority is drawn: high is red, as the not-road-legal items it marks (FR-V7). */
export const priorityType: Record<string, StatusType> = {
  high: 'error',
  normal: 'info',
  low: 'default',
}
