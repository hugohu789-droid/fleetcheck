<script setup lang="ts">
import { NAlert, NButton, NDatePicker, NFormItem, NModal } from 'naive-ui'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useForm } from '@/shared/composables/useForm'
import { isAfterToday, today } from '@/shared/utils/dates'

import { endAssignment } from '../api/drivers'
import { driverWriteError, isStale } from '../errors'
import type { VehicleAssignment } from '../types'

// Ends an assignment today or on an earlier day (FR-V4). Open while `assignment` is one to end.
const assignment = defineModel<VehicleAssignment | null>('assignment', { required: true })
const emit = defineEmits<{ saved: []; stale: [] }>()

const { t } = useI18n()
const endDate = ref<string | null>(null)
// As in AssignDrawer: left as it is, no date is sent and the API takes the organisation's own today.
let openedOn = ''
const saving = ref(false)
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(['endDate'] as const)

watch(assignment, (current) => {
  if (!current) return
  openedOn = today()
  endDate.value = openedOn
  clearErrors()
})

async function confirm() {
  if (!assignment.value) return
  clearErrors()
  if (!endDate.value) {
    fieldErrors.endDate = t('drivers.form.required')
    return
  }
  saving.value = true
  try {
    await endAssignment(assignment.value.id, endDate.value === openedOn ? null : endDate.value)
    assignment.value = null
    emit('saved')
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
    :show="assignment !== null"
    preset="card"
    :title="t('drivers.assignments.endTitle')"
    class="dialog"
    data-test="end-dialog"
    @update:show="assignment = null"
  >
    <template v-if="assignment">
      <p data-test="end-text">
        {{
          t('drivers.assignments.endText', {
            driver: assignment.driver.name,
            plate: assignment.vehicle.plate,
          })
        }}
      </p>
      <NFormItem
        :label="t('drivers.assignments.endDate')"
        :validation-status="fieldErrors.endDate ? 'error' : undefined"
        :feedback="fieldErrors.endDate"
        data-test="endDate-item"
      >
        <NDatePicker
          v-model:formatted-value="endDate"
          placeholder=""
          value-format="yyyy-MM-dd"
          type="date"
          :is-date-disabled="isAfterToday"
          data-test="end-date"
        />
      </NFormItem>
      <NAlert v-if="formError" type="error" data-test="end-error">{{ formError }}</NAlert>
      <div class="actions">
        <NButton :disabled="saving" data-test="end-cancel" @click="assignment = null">{{
          t('drivers.form.cancel')
        }}</NButton>
        <NButton
          type="primary"
          :loading="saving"
          :disabled="saving"
          data-test="end-confirm"
          @click="confirm"
          >{{ t('drivers.assignments.end') }}</NButton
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
