<script setup lang="ts">
import {
  NAlert,
  NButton,
  NDatePicker,
  NForm,
  NFormItem,
  NInput,
  NInputNumber,
  NSelect,
  type FormInst,
  type FormRules,
} from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useForm } from '@/shared/composables/useForm'

import { addComplianceRecord } from '../api/vehicles'
import { useVehicleWrite } from '../composables/useVehicleWrite'
import { chosen, optional, optionalText, rule, wholeNumber, writeErrorMessage } from '../forms'
import { limits, obligationCodes, type Vehicle } from '../types'

// Adds a WoF, CoF, registration or RUC record to a vehicle (FR-V2; specs/vehicles.md, Demo v1, part 2).
// Records are only added: a wrong one is corrected by adding a newer one.
const props = defineProps<{ vehicle: Vehicle }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: [vehicle: Vehicle] }>()

const { t } = useI18n()
const { saving, run } = useVehicleWrite(addComplianceRecord)

const formRef = ref<FormInst | null>(null)
const form = reactive({
  obligationCode: null as string | null,
  issuedOn: null as string | null,
  expiryDate: null as string | null,
  endOdometerKm: null as number | null,
  certificateNumber: '',
  notes: '',
})
const fields = [
  'obligationCode',
  'issuedOn',
  'expiryDate',
  'endOdometerKm',
  'certificateNumber',
  'notes',
] as const
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(fields)

// RUC is limited by distance (an end reading), the others by a printed expiry date: never both (FR-C3a).
const ruc = computed(() => form.obligationCode === 'ruc')

watch(show, (open) => {
  if (!open) return
  Object.assign(form, {
    obligationCode: null,
    issuedOn: null,
    expiryDate: null,
    endOdometerKm: null,
    certificateNumber: '',
    notes: '',
  })
  clearErrors()
  formRef.value?.restoreValidation()
})

// The same rules as the API's AddComplianceRecordRequestValidator (docs/frontend.md, Forms). Dates are
// YYYY-MM-DD strings, which compare correctly as text (docs/frontend.md, Dates).
const rules = computed<FormRules>(() => ({
  obligationCode: [chosen(t)],
  issuedOn: [chosen(t)],
  expiryDate: ruc.value
    ? []
    : [
        chosen(t),
        rule<string | null>((value) =>
          value && form.issuedOn && value < form.issuedOn
            ? t('vehicles.write.expiryBeforeIssue')
            : null,
        ),
      ],
  endOdometerKm: ruc.value ? [wholeNumber(t, 0, () => limits.maxReadingKm)] : [],
  certificateNumber: [optionalText(t, limits.certificateNumber)],
  notes: [optionalText(t, limits.notes)],
}))

const obligationOptions = obligationCodes.map((value) => ({
  value,
  label: t(`vehicles.obligations.${value}`),
}))

async function submit() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is wrong; nothing is sent.
  }
  clearErrors()
  try {
    const saved = await run(props.vehicle.id, {
      obligationCode: form.obligationCode,
      issuedOn: form.issuedOn,
      expiryDate: ruc.value ? null : form.expiryDate,
      endOdometerKm: ruc.value ? form.endOdometerKm : null,
      certificateNumber: optional(form.certificateNumber),
      notes: optional(form.notes),
    })
    show.value = false
    emit('saved', saved)
  } catch (e) {
    formError.value = writeErrorMessage(e, showServerErrors, t)
  }
}

const item = (path: (typeof fields)[number]) => ({
  path,
  validationStatus: fieldErrors[path] ? ('error' as const) : undefined,
  feedback: fieldErrors[path],
  'data-test': `${path}-item`,
})
</script>

<template>
  <FormDrawer v-model:show="show" :title="t('vehicles.write.recordTitle')">
    <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <NFormItem :label="t('vehicles.write.obligation')" v-bind="item('obligationCode')">
        <NSelect
          v-model:value="form.obligationCode"
          placeholder=""
          :options="obligationOptions"
          data-test="obligation"
        />
      </NFormItem>
      <div class="pair">
        <NFormItem :label="t('vehicles.write.issuedOn')" v-bind="item('issuedOn')">
          <NDatePicker
            v-model:formatted-value="form.issuedOn"
            placeholder=""
            value-format="yyyy-MM-dd"
            type="date"
            data-test="issued-on"
          />
        </NFormItem>
        <NFormItem
          v-if="ruc"
          :label="t('vehicles.write.endOdometerKm')"
          v-bind="item('endOdometerKm')"
        >
          <NInputNumber
            v-model:value="form.endOdometerKm"
            placeholder=""
            :show-button="false"
            :input-props="{ name: 'endOdometerKm' }"
            data-test="end-odometer"
          />
        </NFormItem>
        <NFormItem v-else :label="t('vehicles.write.expiryDate')" v-bind="item('expiryDate')">
          <NDatePicker
            v-model:formatted-value="form.expiryDate"
            placeholder=""
            value-format="yyyy-MM-dd"
            type="date"
            data-test="expiry"
          />
        </NFormItem>
      </div>
      <NFormItem :label="t('vehicles.write.certificateNumber')" v-bind="item('certificateNumber')">
        <NInput
          v-model:value="form.certificateNumber"
          placeholder=""
          :input-props="{ name: 'certificateNumber' }"
          data-test="certificate"
        />
      </NFormItem>
      <NFormItem :label="t('vehicles.write.notes')" v-bind="item('notes')">
        <NInput
          v-model:value="form.notes"
          placeholder=""
          type="textarea"
          :input-props="{ name: 'notes' }"
          data-test="notes"
        />
      </NFormItem>
      <div class="actions">
        <NButton :disabled="saving" data-test="cancel" @click="show = false">{{
          t('vehicles.write.cancel')
        }}</NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving"
          data-test="submit"
        >
          {{ t('vehicles.write.add') }}
        </NButton>
      </div>
    </NForm>
  </FormDrawer>
</template>

<style scoped>
.error {
  margin-bottom: 16px;
}

.pair {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
  column-gap: 12px;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
