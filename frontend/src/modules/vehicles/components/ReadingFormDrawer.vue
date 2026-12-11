<script setup lang="ts">
import {
  NAlert,
  NButton,
  NForm,
  NFormItem,
  NInputNumber,
  type FormInst,
  type FormRules,
} from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useForm } from '@/shared/composables/useForm'

import { addOdometerReading } from '../api/vehicles'
import { useVehicleWrite } from '../composables/useVehicleWrite'
import { formatKm } from '../format'
import { rule, wholeNumber, writeErrorMessage } from '../forms'
import { limits, type Vehicle } from '../types'

// Adds an odometer reading, taken now (FR-V3; specs/vehicles.md, Demo v1, part 2).
const props = defineProps<{ vehicle: Vehicle }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: [vehicle: Vehicle] }>()

const { t } = useI18n()
const { saving, run } = useVehicleWrite(addOdometerReading)

const formRef = ref<FormInst | null>(null)
const form = reactive({ readingKm: null as number | null })
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(['readingKm'] as const)

const latest = computed(() =>
  props.vehicle.odometer ? Number(props.vehicle.odometer.readingKm) : null,
)

watch(show, (open) => {
  if (!open) return
  form.readingKm = null
  clearErrors()
  formRef.value?.restoreValidation()
})

// The API's rules: 0 to 2,000,000 km, and not lower than the latest reading, since meter changes come
// after Demo v1 (FR-V3a). The server checks the latest again, as another reading may have come in.
const rules: FormRules = {
  readingKm: [
    wholeNumber(t, 0, () => limits.maxReadingKm),
    rule<number | null>((value) =>
      value !== null && latest.value !== null && value < latest.value
        ? t('vehicles.write.readingTooLow', { km: formatKm(t, latest.value) })
        : null,
    ),
  ],
}

async function submit() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is wrong; nothing is sent.
  }
  clearErrors()
  try {
    const saved = await run(props.vehicle.id, { readingKm: form.readingKm })
    show.value = false
    emit('saved', saved)
  } catch (e) {
    formError.value = writeErrorMessage(e, showServerErrors, t)
  }
}
</script>

<template>
  <FormDrawer v-model:show="show" :title="t('vehicles.write.readingTitle')">
    <p v-if="latest !== null" class="intro" data-test="latest-reading">
      {{ t('vehicles.write.latestReading', { km: formatKm(t, latest) }) }}
    </p>
    <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <NFormItem
        :label="t('vehicles.write.readingKm')"
        path="readingKm"
        :validation-status="fieldErrors.readingKm ? 'error' : undefined"
        :feedback="fieldErrors.readingKm"
        data-test="readingKm-item"
      >
        <NInputNumber
          v-model:value="form.readingKm"
          placeholder=""
          :show-button="false"
          :input-props="{ name: 'readingKm' }"
          data-test="reading"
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
.intro {
  margin: 0 0 16px;
  color: var(--fc-text-secondary);
}

.error {
  margin-bottom: 16px;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
