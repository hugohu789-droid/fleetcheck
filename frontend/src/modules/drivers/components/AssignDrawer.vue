<script setup lang="ts">
import { NAlert, NButton, NDatePicker, NForm, NFormItem, NSelect } from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useChoices } from '@/shared/composables/useChoices'
import { useForm } from '@/shared/composables/useForm'
import { formatDate, isAfterToday, today } from '@/shared/utils/dates'

import { assignVehicle, findDrivers, findVehicles } from '../api/drivers'
import { driverWriteError, isStale } from '../errors'
import type { Driver, DriverLicence } from '../types'

// Assigns a vehicle to a driver (FR-V4): the driver page gives the driver and this asks for the vehicle, the vehicle
// page the other way round. An expired licence stops it, as in the API; one that expires soon, or was never given, is said.
// `licence` is the given driver's; null, like a driver's in the list, for who may not see it.
const props = defineProps<{
  vehicleId?: string
  driverId?: string
  licence?: DriverLicence | null
}>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: []; stale: [] }>()

const { t } = useI18n()
const choosing = computed(() => (props.driverId ? 'vehicleId' : 'driverId'))
const given = computed(() => (props.driverId ? 'driverId' : 'vehicleId'))
const label = computed(() =>
  t(props.driverId ? 'drivers.assignments.vehicle' : 'drivers.assignments.driver'),
)
const licences = new Map<string, DriverLicence | null>()
function driverChoice({ id, name, licence }: Driver) {
  licences.set(id, licence)
  const expired = licence?.status === 'overdue'
  return {
    value: id,
    label: expired ? t('drivers.licence.expiredChoice', { name }) : name,
    disabled: expired,
  }
}
const choices = useChoices(async (search) =>
  props.driverId ? findVehicles(search) : (await findDrivers(search)).map(driverChoice),
)
const form = reactive({ chosen: null as string | null, startDate: null as string | null })
// The day shown when the form opened. Left as it is, no date is sent and the API takes today in the organisation's own
// time zone, which the front end does not know (FR-V4).
let openedOn = ''
const licence = computed(() =>
  props.driverId ? props.licence : form.chosen ? licences.get(form.chosen) : null,
)
const licenceNotice = computed(() => {
  const date = licence.value?.expiresOn ? formatDate(licence.value.expiresOn) : ''
  switch (licence.value?.status) {
    case 'overdue':
      return { type: 'error' as const, text: t('drivers.licence.assignExpired', { date }) }
    case 'due_soon':
      return { type: 'warning' as const, text: t('drivers.licence.assignDueSoon', { date }) }
    case 'none':
      return { type: 'info' as const, text: t('drivers.licence.assignNone') }
    default:
      return null
  }
})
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
      <NAlert
        v-if="licenceNotice"
        :type="licenceNotice.type"
        class="error"
        data-test="licence-notice"
        >{{ licenceNotice.text }}</NAlert
      >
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
          :disabled="saving || licence?.status === 'overdue'"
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
