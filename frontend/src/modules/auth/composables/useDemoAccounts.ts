import { ref } from 'vue'

import { errorStatus } from '@/shared/api/errors'

import { getDemoAccounts, type DemoAccount } from '../api/auth'

/**
 * The demo accounts for the login page (FR-A4). `demoMode` turns false when the API answers 404 (demo mode
 * off), so the page shows neither the list nor the wake-up note; any other failure can be retried.
 */
export function useDemoAccounts() {
  const accounts = ref<DemoAccount[]>([])
  const demoMode = ref(true)
  const loading = ref(false)
  const failed = ref(false)

  async function load() {
    loading.value = true
    failed.value = false
    try {
      accounts.value = await getDemoAccounts()
    } catch (error) {
      if (errorStatus(error) === 404) {
        demoMode.value = false
      } else {
        failed.value = true
      }
    } finally {
      loading.value = false
    }
  }

  return { accounts, demoMode, loading, failed, load }
}
