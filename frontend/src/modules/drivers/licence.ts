import type { StatusType } from '@/shared/components/StatusTag.vue'

/** How each status of a licence is drawn; `none` and `ok` need no tag (specs/vehicles.md, driver licences). */
export const licenceTag: Record<string, StatusType> = {
  renewable: 'info',
  due_soon: 'warning',
  overdue: 'error',
}

/** The codes the API sends and filters by, the most urgent first. */
export const licenceStatuses = ['overdue', 'due_soon', 'renewable', 'ok', 'none'] as const
