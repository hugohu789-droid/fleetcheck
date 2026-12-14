import { useDebounceFn } from '@vueuse/core'
import { ref, shallowRef } from 'vue'

/** One choice of a select that searches the API; a disabled one is shown but cannot be chosen. */
export type Choice = { value: string; label: string; disabled?: boolean }

/**
 * The options of a select that searches the API as the user types. `start` loads the first ones as the form opens; the
 * value already chosen then stays among them, so the select can name it whatever a search finds.
 */
export function useChoices(find: (search: string) => Promise<Choice[]>) {
  const options = shallowRef<Choice[]>([])
  const loading = ref(false)
  const failed = ref(false)
  let held: Choice[] = []
  // Only the latest request's answer is shown, as in useTable.
  let latest = 0

  async function load(search: string) {
    const request = ++latest
    loading.value = true
    failed.value = false
    try {
      const found = await find(search)
      if (request !== latest) return
      const missing = held.filter((h) => !found.some((choice) => choice.value === h.value))
      options.value = [...missing, ...found]
    } catch {
      if (request === latest) failed.value = true
    } finally {
      if (request === latest) loading.value = false
    }
  }

  function start(chosen?: Choice) {
    held = chosen ? [chosen] : []
    options.value = held
    void load('')
  }

  return {
    options,
    loading,
    failed,
    start,
    search: useDebounceFn((text: string) => load(text.trim()), 300),
  }
}
