import { ref } from 'vue'
import { useI18n } from 'vue-i18n'

import type { FilesOwner } from '@/modules/files'
import { formatDate } from '@/shared/utils/dates'

import type { LogEntry } from '../types'

/** The entry whose photos are open, as the photos drawer takes it. */
export function useEntryFiles() {
  const { t } = useI18n()
  const filesOf = ref<FilesOwner | null>(null)

  function openFiles(entry: LogEntry) {
    filesOf.value = {
      kind: 'entry',
      id: entry.id,
      name: t('logEntries.filesOf', {
        type: t(`logEntries.types.${entry.type}`),
        date: formatDate(entry.date),
      }),
      files: entry.files,
      canChange: entry.canChange,
    }
  }

  return { filesOf, openFiles }
}
