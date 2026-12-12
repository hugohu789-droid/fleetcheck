import type { StatusType } from '@/shared/components/StatusTag.vue'

import type { OrganisationStatus } from './types'

/** How each organisation status is drawn (FR-T1): only a working organisation is green. */
export const organisationStatusType: Record<OrganisationStatus | string, StatusType> = {
  active: 'success',
  trial: 'info',
  suspended: 'warning',
  cancelled: 'default',
}
