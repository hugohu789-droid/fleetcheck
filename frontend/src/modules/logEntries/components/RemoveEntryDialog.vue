<script setup lang="ts">
import { NAlert, NButton, NModal } from 'naive-ui'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { formatDate } from '@/shared/utils/dates'

import { removeLogEntry } from '../api/logEntries'
import { isStale, logEntryError } from '../errors'
import type { LogEntry } from '../types'

// Takes an entry out of the lists and totals. Open while `entry` is one to remove.
const entry = defineModel<LogEntry | null>('entry', { required: true })
const emit = defineEmits<{ saved: []; stale: [] }>()

const { t } = useI18n()
const saving = ref(false)
const error = ref<string | null>(null)
watch(entry, () => (error.value = null))

async function confirm() {
  if (!entry.value) return
  saving.value = true
  error.value = null
  try {
    await removeLogEntry(entry.value)
    entry.value = null
    emit('saved')
  } catch (e) {
    error.value = logEntryError(e, t)
    if (isStale(e)) emit('stale')
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <NModal
    :show="entry !== null"
    preset="card"
    :title="t('logEntries.removeTitle')"
    class="dialog"
    data-test="remove-dialog"
    @update:show="entry = null"
  >
    <template v-if="entry">
      <p data-test="remove-text">
        {{
          t('logEntries.removeText', {
            type: t(`logEntries.types.${entry.type}`),
            date: formatDate(entry.date),
            plate: entry.vehicle.plate,
          })
        }}
      </p>
      <NAlert v-if="error" type="error" data-test="remove-error">{{ error }}</NAlert>
      <div class="actions">
        <NButton :disabled="saving" data-test="remove-cancel" @click="entry = null">{{
          t('logEntries.form.cancel')
        }}</NButton>
        <NButton
          type="error"
          :loading="saving"
          :disabled="saving"
          data-test="remove-confirm"
          @click="confirm"
          >{{ t('logEntries.remove') }}</NButton
        >
      </div>
    </template>
  </NModal>
</template>

<style scoped>
.dialog {
  width: min(480px, calc(100vw - 32px));
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 16px;
}
</style>
