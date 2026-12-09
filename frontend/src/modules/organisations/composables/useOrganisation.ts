import { ref, shallowRef, watch, type Ref } from 'vue'

import { errorStatus } from '@/shared/api/errors'

import { getOrganisation } from '../api/organisations'
import type { Organisation } from '../types'

/**
 * One organisation for its page (SPEC 7.2). `notFound` is kept apart from `failed`: a missing record
 * (404, or another organisation's, SPEC 7.1) gets its own message, not a retry.
 */
export function useOrganisation(organisationId: Ref<string>) {
  const organisation = shallowRef<Organisation | null>(null)
  const loading = ref(false)
  const failed = ref(false)
  const notFound = ref(false)
  // Only the latest request's answer is shown, as in useTable.
  let latest = 0

  async function reload() {
    const request = ++latest
    loading.value = true
    failed.value = false
    notFound.value = false
    try {
      const found = await getOrganisation(organisationId.value)
      if (request === latest) organisation.value = found
    } catch (error) {
      if (request === latest) {
        organisation.value = null
        if (errorStatus(error) === 404) notFound.value = true
        else failed.value = true
      }
    } finally {
      if (request === latest) loading.value = false
    }
  }

  watch(organisationId, () => void reload(), { immediate: true })

  return { organisation, loading, failed, notFound, reload }
}
