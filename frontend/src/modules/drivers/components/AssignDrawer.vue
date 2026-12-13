<script setup lang="ts">
import { NAlert, NButton, NDatePicker, NForm, NFormItem, NSelect } from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useChoices } from '@/shared/composables/useChoices'
import { useForm } from '@/shared/composables/useForm'
import { isAfterToday, today } from '@/shared/utils/dates'

import { assignVehicle, findDrivers, findVehicles } from '../api/drivers'
import { driverWriteError, isStale } from '../errors'

// Assigns a vehicle to a driver (FR-V4): the driver page gives the driver and this asks for the vehicle, the vehicle
// page the other way round.
const props = defineProps<{ vehicleId?: string; driverId?: string }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: []; stale: [] }>()

const { t } = useI18n()
const choosing = computed(() => (props.driverId ? 'vehicleId' : 'driverId'))
const given = computed(() => (props.driverId ? 'driverId' : 'vehicleId'))
const label = computed(() =>
  t(props.driverId ? 'drivers.assignments.vehicle' : 'drivers.assignments.driver'),
)
const choices = useChoices((search) =>
  props.driverId ? findVehicles(search) : findDrivers(search),
)
const form = reactive({ chosen: null as string | null, startDate: null as string | null })
// The day shown when the form opened. Left as it is, no date is sent and the API takes today in the organisation's own
// time zone, which the front end does not know (FR-V4).
let openedOn = ''
const saving = ref(false)
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm([
  'vehicleId',
  'driverId',
  'startDate',
] as const)

watch(show, (open) => {
  if (!open) return
  form.chosen = null
  openedOn = today()
  form.startDate = openedOn
  clearErrors()
  choices.start()
})

async function submit() {
  clearErrors()
  if (!form.chosen) fieldErrors[choosing.value] = t('drivers.form.required')
  if (!form.startDate) fieldErrors.startDate = t('drivers.form.required')
  if (!form.chosen || !form.startDate) return
  saving.value = true
  try {
    await assignVehicle({
      vehicleId: props.vehicleId ?? form.chosen,
      driverId: props.driverId ?? form.chosen,
      startDate: form.startDate === openedOn ? null : form.startDate,
    })
    show.value = false
    emit('saved')
  } catch (e) {
    if (!showServerErrors(e)) formError.value = driverWriteError(e, t)
    // The page's own driver or vehicle refused (archived meanwhile) has no input here: shown at the top.
    formError.value ??= fieldErrors[given.value] ?? null
    if (isStale(e) || fieldErrors[given.value]) emit('stale')
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <FormDrawer
    v-model:show="show"
    :title="t(driverId ? 'drivers.assignments.assignVehicle' : 'drivers.assignments.assignDriver')"
  >
    <NForm @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <NFormItem
        :label="label"
        :validation-status="fieldErrors[choosing] ? 'error' : undefined"
        :feedback="fieldErrors[choosing]"
        data-test="choice-item"
      >
        <NSelect
          v-model:value="form.chosen"
          filterable
          remote
          :placeholder="t('drivers.form.searchPlaceholder')"
          :options="choices.options.value"
          :loading="choices.loading.value"
          :input-props="{ 'aria-label': label }"
          data-test="choice"
          @search="choices.search"
        />
      </NFormItem>
      <NAlert v-if="choices.failed.value" type="error" class="error" data-test="choices-failed">{{
        t('drivers.form.choicesFailed')
      }}</NAlert>
      <NFormItem
        :label="t('drivers.assignments.startDate')"
        :validation-status="fieldErrors.startDate ? 'error' : undefined"
        :feedback="fieldErrors.startDate"
        data-test="startDate-item"
      >
        <!-- Today or earlier, as the API: a later day cannot be picked. -->
        <NDatePicker
          v-model:formatted-value="form.startDate"
          placeholder=""
          value-format="yyyy-MM-dd"
          type="date"
          :is-date-disabled="isAfterToday"
          data-test="start-date"
        />
      </NFormItem>
      <div class="actions">
        <NButton :disabled="saving" data-test="cancel" @click="show = false">{{
          t('drivers.form.cancel')
        }}</NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving"
          data-test="submit"
          >{{ t('drivers.assignments.assign') }}</NButton
        >
      </div>
    </NForm>
  </FormDrawer>
</template>

<style scoped>
.error {
  margin-bottom: 16px;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
