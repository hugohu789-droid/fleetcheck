import { onScopeDispose, ref, toValue, watch, type MaybeRefOrGetter } from 'vue'

import { openFile } from '../api/files'

/** The picture of a file as an address an `<img>` can show; read again when the file changes, and let go afterwards. */
export function usePicture(id: MaybeRefOrGetter<string | null>, size?: 'small') {
  const url = ref<string | null>(null)
  const failed = ref(false)
  let latest = 0

  function letGo() {
    if (url.value) URL.revokeObjectURL(url.value)
    url.value = null
  }
  watch(
    () => toValue(id),
    async (wanted) => {
      const request = ++latest
      letGo()
      failed.value = false
      if (!wanted) return
      try {
        const picture = await openFile(wanted, size)
        if (request === latest) url.value = URL.createObjectURL(picture)
      } catch {
        if (request === latest) failed.value = true
      }
    },
    { immediate: true },
  )
  onScopeDispose(() => {
    latest++ // An answer still on its way is not shown.
    letGo()
  })

  return { url, failed }
}
