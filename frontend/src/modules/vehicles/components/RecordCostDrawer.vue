<script setup lang="ts">
import { NAlert, NButton, NForm, type FormInst, type FormRules } from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { amountError, gstError, type Message } from '@/modules/logEntries'
import { problemCode } from '@/shared/api/errors'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useForm } from '@/shared/composables/useForm'
import { formatDate } from '@/shared/utils/dates'

import { addRecordCost } from '../api/vehicles'
import { useVehicleWrite } from '../composables/useVehicleWrite'
import { rule, writeErrorMessage } from '../forms'
import type { ComplianceRecord, Vehicle } from '../types'

import RecordCostFields from './RecordCostFields.vue'

// What a compliance record cost, when none was given with it or it was removed (specs/maintenance-and-usage.md,
// "Vehicle log", task 2). Open while there is a record.
const props = defineProps<{ vehicle: Vehicle }>()
const record = defineModel<ComplianceRecord | null>('record', { required: true })
// `stale`: the record has a cost by now.
const emit = defineEmits<{ saved: [vehicle: Vehicle]; stale: [] }>()

const { t } = useI18n()
const { saving, run } = useVehicleWrite(addRecordCost)
const formRef = ref<FormInst | null>(null)
const blank = () => ({
  amount: null as number | null,
  gstAmount: null as number | null,
  paymentMethod: 'company',
})
const form = reactive(blank())
const fields = ['amount', 'gstAmount', 'paymentMethod'] as const
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(fields)

const show = computed({
  get: () => record.value !== null,
  set: (open) => {
    if (!open) record.value = null
  },
})
// Kept while the drawer closes, so its title does not change under the user's eyes.
const title = ref('')
watch(record, (opened) => {
  if (!opened) return
  title.value = t('vehicles.write.costTitle', {
    record: t(`vehicles.obligations.${opened.obligationCode}`),
    date: formatDate(opened.issuedOn),
  })
  Object.assign(form, blank())
  clearErrors()
  formRef.value?.restoreValidation()
})

const text = (message: Message | null) => message && t(message.key, message.values ?? {})
const rules: FormRules = {
  amount: [rule<number | null>((value) => text(amountError(value ?? null, true)))],
  gstAmount: [rule<number | null>((value) => text(gstError(value ?? null, form.amount)))],
}

async function submit() {
  if (!record.value) return
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is wrong; nothing is sent.
  }
  clearErrors()
  try {
    const saved = await run(props.vehicle.id, record.value.id, { ...form })
    show.value = false
    emit('saved', saved)
  } catch (e) {
    if (problemCode(e) === 'row-changed') {
      formError.value = t('vehicles.write.costExists')
      emit('stale')
    } else {
      formError.value = writeErrorMessage(e, showServerErrors, t)
    }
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
  <FormDrawer v-model:show="show" :title="title">
    <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <RecordCostFields
        v-model:amount="form.amount"
        v-model:gst-amount="form.gstAmount"
        v-model:payment-method="form.paymentMethod"
        :item="item"
      />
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

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
