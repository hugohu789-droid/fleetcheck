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

import { useAuthStore } from '@/modules/auth'
import { amountError, gstError, type Message } from '@/modules/logEntries'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useForm } from '@/shared/composables/useForm'
import { today } from '@/shared/utils/dates'

import { addComplianceRecord } from '../api/vehicles'
import { useVehicleWrite } from '../composables/useVehicleWrite'
import {
  chosen,
  optional,
  optionalText,
  optionalWholeNumber,
  requiredText,
  rule,
  wholeNumber,
  writeErrorMessage,
} from '../forms'
import { inspectionResults, inspections, limits, obligationCodes, type Vehicle } from '../types'

import RecordCostFields from './RecordCostFields.vue'

// Adds a WoF, CoF, registration or RUC record to a vehicle (FR-V2; specs/vehicles.md, Demo v1, part 2).
// An inspection can be recorded as failed, and says where and at what reading it was done
// (specs/maintenance-and-usage.md, "Vehicle log", task 1).
// Records are only added: a wrong one is corrected by adding a newer one.
/** `obligationCode`: the record to start with, when a due item asks for it. */
const props = defineProps<{ vehicle: Vehicle; obligationCode?: string | null }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: [vehicle: Vehicle] }>()

const { t } = useI18n()
const auth = useAuthStore()
const { saving, run } = useVehicleWrite(addComplianceRecord)

const formRef = ref<FormInst | null>(null)
const blank = () => ({
  obligationCode: null as string | null,
  result: 'passed' as string,
  issuedOn: null as string | null,
  expiryDate: null as string | null,
  endOdometerKm: null as number | null,
  failureReason: '',
  placeName: '',
  placeAddress: '',
  odometerKm: null as number | null,
  certificateNumber: '',
  notes: '',
  amount: null as number | null,
  gstAmount: null as number | null,
  paymentMethod: 'company',
})
const form = reactive(blank())
const fields = [
  'obligationCode',
  'result',
  'issuedOn',
  'expiryDate',
  'endOdometerKm',
  'failureReason',
  'placeName',
  'placeAddress',
  'odometerKm',
  'certificateNumber',
  'notes',
  'amount',
  'gstAmount',
  'paymentMethod',
] as const
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(fields)

// RUC is limited by distance (an end reading), the others by a printed expiry date: never both (FR-C3a).
const ruc = computed(() => form.obligationCode === 'ruc')
const inspection = computed(() => inspections.includes(form.obligationCode ?? ''))
// A failed inspection prints no expiry date; the earlier record's still stands.
const inspectionFailed = computed(() => inspection.value && form.result === 'failed')

watch(show, (open) => {
  if (!open) return
  Object.assign(form, blank(), { obligationCode: props.obligationCode ?? null })
  clearErrors()
  formRef.value?.restoreValidation()
})

// The same rules as the API's AddComplianceRecordRequestValidator (docs/frontend.md, Forms). Dates are
// YYYY-MM-DD strings, which compare correctly as text (docs/frontend.md, Dates).
const rules = computed<FormRules>(() => ({
  obligationCode: [chosen(t)],
  issuedOn: [
    chosen(t),
    // A future pass may be recorded ahead; a failure or a cost has happened.
    rule<string | null>((value) =>
      value && value > today() && (inspectionFailed.value || form.amount !== null)
        ? t('vehicles.write.notInFuture')
        : null,
    ),
  ],
  expiryDate:
    ruc.value || inspectionFailed.value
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
  failureReason: inspectionFailed.value ? [requiredText(t, limits.failureReason)] : [],
  placeName: [optionalText(t, limits.placeName)],
  placeAddress: [optionalText(t, limits.placeAddress)],
  odometerKm: inspection.value ? [optionalWholeNumber(t, 0, () => limits.maxReadingKm)] : [],
  certificateNumber: [optionalText(t, limits.certificateNumber)],
  notes: [optionalText(t, limits.notes)],
  amount: [rule<number | null>((value) => text(amountError(value ?? null, false)))],
  gstAmount: [rule<number | null>((value) => text(gstError(value ?? null, form.amount)))],
}))
const text = (message: Message | null) => message && t(message.key, message.values ?? {})

const obligationOptions = obligationCodes.map((value) => ({
  value,
  label: t(`vehicles.obligations.${value}`),
}))

const resultOptions = inspectionResults.map((value) => ({
  value,
  label: t(`vehicles.inspectionResults.${value}`),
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
      expiryDate: ruc.value || inspectionFailed.value ? null : form.expiryDate,
      endOdometerKm: ruc.value ? form.endOdometerKm : null,
      certificateNumber: optional(form.certificateNumber),
      notes: optional(form.notes),
      // What is typed for an inspection is not sent when the record turned out to be of another kind.
      result: inspectionFailed.value ? 'failed' : 'passed',
      failureReason: inspectionFailed.value ? optional(form.failureReason) : null,
      placeName: inspection.value ? optional(form.placeName) : null,
      placeAddress: inspection.value ? optional(form.placeAddress) : null,
      odometerKm: inspection.value ? form.odometerKm : null,
      amount: form.amount,
      gstAmount: form.amount === null ? null : form.gstAmount,
      paymentMethod: form.amount === null ? null : form.paymentMethod,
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
      <NFormItem v-if="inspection" :label="t('vehicles.write.result')" v-bind="item('result')">
        <NSelect v-model:value="form.result" :options="resultOptions" data-test="result" />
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
        <NFormItem
          v-else-if="!inspectionFailed"
          :label="t('vehicles.write.expiryDate')"
          v-bind="item('expiryDate')"
        >
          <NDatePicker
            v-model:formatted-value="form.expiryDate"
            placeholder=""
            value-format="yyyy-MM-dd"
            type="date"
            data-test="expiry"
          />
        </NFormItem>
      </div>
      <NFormItem
        v-if="inspectionFailed"
        :label="t('vehicles.write.failureReason')"
        v-bind="item('failureReason')"
      >
        <NInput
          v-model:value="form.failureReason"
          placeholder=""
          type="textarea"
          :autosize="{ minRows: 2 }"
          :input-props="{ name: 'failureReason' }"
          data-test="failure-reason-input"
        />
      </NFormItem>
      <template v-if="inspection">
        <NFormItem :label="t('vehicles.write.placeName')" v-bind="item('placeName')">
          <NInput
            v-model:value="form.placeName"
            placeholder=""
            :input-props="{ name: 'placeName' }"
            data-test="place-name"
          />
        </NFormItem>
        <NFormItem :label="t('vehicles.write.placeAddress')" v-bind="item('placeAddress')">
          <NInput
            v-model:value="form.placeAddress"
            placeholder=""
            :input-props="{ name: 'placeAddress' }"
            data-test="place-address"
          />
        </NFormItem>
        <NFormItem :label="t('vehicles.write.odometerKm')" v-bind="item('odometerKm')">
          <NInputNumber
            v-model:value="form.odometerKm"
            placeholder=""
            :show-button="false"
            :input-props="{ name: 'odometerKm', inputmode: 'numeric' }"
            data-test="paper-odometer"
          />
        </NFormItem>
      </template>
      <NFormItem :label="t('vehicles.write.certificateNumber')" v-bind="item('certificateNumber')">
        <NInput
          v-model:value="form.certificateNumber"
          placeholder=""
          :input-props="{ name: 'certificateNumber' }"
          data-test="certificate"
        />
      </NFormItem>
      <RecordCostFields
        v-if="auth.hasPermission('cost:write')"
        v-model:amount="form.amount"
        v-model:gst-amount="form.gstAmount"
        v-model:payment-method="form.paymentMethod"
        :item="item"
      />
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
