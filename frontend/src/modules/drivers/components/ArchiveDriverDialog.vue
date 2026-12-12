<script setup lang="ts">
import { NAlert, NButton, NModal } from 'naive-ui'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { archiveDriver } from '../api/drivers'
import { driverWriteError, isStale } from '../errors'
import type { DriverDetail } from '../types'

// Confirms archiving a driver, which also ends their current assignments (FR-V4).
const props = defineProps<{ driver: DriverDetail }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: [driver: DriverDetail]; stale: [] }>()

const { t } = useI18n()
const saving = ref(false)
const error = ref<string | null>(null)
watch(show, (open) => {
  if (open) error.value = null
})

async function confirm() {
  saving.value = true
  error.value = null
  try {
    const archived = await archiveDriver(props.driver.id, props.driver.rowVersion)
    show.value = false
    emit('saved', archived)
  } catch (e) {
    error.value = driverWriteError(e, t)
    if (isStale(e)) emit('stale')
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <NModal
    v-model:show="show"
    preset="card"
    :title="t('drivers.archive.title')"
    class="dialog"
    data-test="archive-dialog"
  >
    <p>{{ t('drivers.archive.text', { name: driver.name }) }}</p>
    <NAlert v-if="error" type="error" data-test="archive-error">{{ error }}</NAlert>
    <div class="actions">
      <NButton :disabled="saving" data-test="archive-cancel" @click="show = false">{{
        t('drivers.form.cancel')
      }}</NButton>
      <NButton
        type="error"
        :loading="saving"
        :disabled="saving"
        data-test="archive-confirm"
        @click="confirm"
        >{{ t('drivers.archive.confirm') }}</NButton
      >
    </div>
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
