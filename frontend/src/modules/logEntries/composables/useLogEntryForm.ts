import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'

import { useForm } from '@/shared/composables/useForm'

import { createLogEntry, updateLogEntry } from '../api/logEntries'
import { isStale, logEntryError } from '../errors'
import { blankForm, checkForm, fieldsOf, formOf, toFields, type Field } from '../forms'
import type { LogEntry } from '../types'

const fields = Object.keys(blankForm()) as Field[]

/** The state of the entry form: for a new entry of `vehicleId`, or a change of an existing one. */
export function useLogEntryForm() {
  const { t } = useI18n()
  const form = ref(blankForm())
  const entry = ref<LogEntry | null>(null)
  const saving = ref(false)
  const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(fields)
  const shown = computed(() => new Set(fieldsOf(form.value.type)))

  function start(existing: LogEntry | null) {
    entry.value = existing
    form.value = existing ? formOf(existing) : blankForm()
    clearErrors()
  }

  /** Saves it when the form is right; answers whether it was saved, or is out of date and must be read again. */
  async function save(vehicleId: string): Promise<'saved' | 'stale' | 'refused'> {
    clearErrors()
    for (const [field, message] of Object.entries(checkForm(form.value)))
      fieldErrors[field as Field] = t(message.key, message.values ?? {})
    if (Object.keys(fieldErrors).length > 0) return 'refused'

    saving.value = true
    try {
      const body = toFields(form.value)
      if (entry.value)
        await updateLogEntry(entry.value.id, { ...body, rowVersion: entry.value.rowVersion })
      else await createLogEntry({ ...body, vehicleId, type: form.value.type })
      return 'saved'
    } catch (e) {
      if (!showServerErrors(e)) formError.value = logEntryError(e, t)
      return isStale(e) ? 'stale' : 'refused'
    } finally {
      saving.value = false
    }
  }

  return { form, entry, shown, saving, fieldErrors, formError, start, save }
}
