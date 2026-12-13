<script setup lang="ts">
import { NAlert, NButton, NFormItem, NInputNumber, NModal } from 'naive-ui'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import type { ApiSchema } from '@/shared/api/types'
import { useForm } from '@/shared/composables/useForm'

import { returnVehicle } from '../api/drivers'
import { driverWriteError, isStale } from '../errors'

// The signed-in user returns the vehicle assigned to them, today, with its last odometer reading if they give one
// (specs/maintenance-and-usage.md, "Vehicle log", task 1). The API checks the reading, as for any other.
const props = defineProps<{ vehicle: ApiSchema<'VehicleResponse'> }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ returned: []; stale: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
const readingKm = ref<number | null>(null)
const saving = ref(false)
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(['readingKm'] as const)

watch(show, (open) => {
  if (!open) return
  readingKm.value = null
  clearErrors()
})

async function confirm() {
  if (!props.vehicle.myAssignmentId) return
  clearErrors()
  saving.value = true
  try {
    await returnVehicle(props.vehicle.myAssignmentId, readingKm.value)
    show.value = false
    emit('returned')
  } catch (e) {
    if (!showServerErrors(e)) formError.value = driverWriteError(e, t)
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
    :title="t('drivers.assignments.returnTitle')"
    class="dialog"
    data-test="return-dialog"
  >
    <p data-test="return-text">
      {{ t('drivers.assignments.returnText', { plate: vehicle.plate }) }}
      <template v-if="!auth.hasPermission('vehicle:assign')">
        {{ t('drivers.assignments.returnNoWayBack') }}
      </template>
    </p>
    <NFormItem
      :label="t('drivers.assignments.returnReading')"
      :validation-status="fieldErrors.readingKm ? 'error' : undefined"
      :feedback="fieldErrors.readingKm"
      data-test="readingKm-item"
    >
      <NInputNumber
        v-model:value="readingKm"
        placeholder=""
        :precision="0"
        :show-button="false"
        :input-props="{ name: 'readingKm', inputmode: 'numeric' }"
        data-test="return-reading"
      />
    </NFormItem>
    <NAlert v-if="formError" type="error" data-test="return-error">{{ formError }}</NAlert>
    <div class="actions">
      <NButton :disabled="saving" data-test="return-cancel" @click="show = false">{{
        t('drivers.form.cancel')
      }}</NButton>
      <NButton
        type="primary"
        :loading="saving"
        :disabled="saving"
        data-test="return-confirm"
        @click="confirm"
        >{{ t('drivers.assignments.return') }}</NButton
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
