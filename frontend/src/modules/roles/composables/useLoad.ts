import { ref, shallowRef } from 'vue'

import { errorStatus } from '@/shared/api/errors'

/**
 * Something read from the API for a page: `notFound` (404, another organisation's included) is kept apart from
 * `failed`, which offers a retry. Only the latest request's answer is shown.
 */
export function useLoad<T>(read: () => Promise<T>) {
  const data = shallowRef<T | null>(null)
  const loading = ref(false)
  const failed = ref(false)
  const notFound = ref(false)
  let latest = 0

  async function reload() {
    const request = ++latest
    loading.value = true
    failed.value = false
    notFound.value = false
    try {
      const found = await read()
      if (request === latest) data.value = found
    } catch (error) {
      if (request !== latest) return
      data.value = null
      if (errorStatus(error) === 404) notFound.value = true
      else failed.value = true
    } finally {
      if (request === latest) loading.value = false
    }
  }

  return { data, loading, failed, notFound, reload }
}
