import { ref, shallowRef, watch, type Ref } from 'vue'

import { errorStatus } from '@/shared/api/errors'

import { getVehicle } from '../api/vehicles'
import type { Vehicle } from '../types'

/**
 * One vehicle for its page. `notFound` is kept apart from `failed`: a missing vehicle (404, or another
 * organisation's, SPEC 7.1) gets its own message, not a retry.
 */
export function useVehicle(vehicleId: Ref<string>) {
  const vehicle = shallowRef<Vehicle | null>(null)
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
      const found = await getVehicle(vehicleId.value)
      if (request === latest) vehicle.value = found
    } catch (error) {
      if (request === latest) {
        vehicle.value = null
        if (errorStatus(error) === 404) notFound.value = true
        else failed.value = true
      }
    } finally {
      if (request === latest) loading.value = false
    }
  }

  watch(vehicleId, () => void reload(), { immediate: true })

  return { vehicle, loading, failed, notFound, reload }
}
