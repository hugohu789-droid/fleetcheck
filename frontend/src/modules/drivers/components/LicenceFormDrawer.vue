<script setup lang="ts">
import { NAlert, NButton, NDatePicker, NForm, NFormItem } from 'naive-ui'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useForm } from '@/shared/composables/useForm'

import { driverWriteError, isStale } from '../errors'

// The expiry date of a driver's licence, changed by the driver (Profile) or by whoever edits drivers (the driver page);
// `store` sends it. Nothing else of the licence is asked for.
const props = defineProps<{
  expiresOn: string | null
  store: (expiresOn: string | null) => Promise<void>
}>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ stale: [] }>()

const { t } = useI18n()
const date = ref<string | null>(null)
const saving = ref(false)
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(['expiresOn'] as const)

watch(show, (open) => {
  if (!open) return
  date.value = props.expiresOn
  clearErrors()
})
// Changed by someone else meanwhile (409): the form shows their date.
watch(
  () => props.expiresOn,
  (expiresOn) => (date.value = expiresOn),
)

async function submit() {
  clearErrors()
  saving.value = true
  try {
    await props.store(date.value)
    show.value = false
  } catch (e) {
    if (!showServerErrors(e)) formError.value = driverWriteError(e, t)
    if (isStale(e)) emit('stale')
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <FormDrawer v-model:show="show" :title="t('drivers.licence.formTitle')">
    <NForm @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <NFormItem
        :label="t('drivers.licence.expiresOn')"
        :validation-status="fieldErrors.expiresOn ? 'error' : undefined"
        :feedback="fieldErrors.expiresOn"
        data-test="expiresOn-item"
      >
        <NDatePicker
          v-model:formatted-value="date"
          placeholder=""
          value-format="yyyy-MM-dd"
          type="date"
          clearable
          data-test="licence-date"
        />
      </NFormItem>
      <p class="hint">{{ t('drivers.licence.hint') }}</p>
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
          >{{ t('drivers.form.save') }}</NButton
        >
      </div>
    </NForm>
  </FormDrawer>
</template>

<style scoped>
.error {
  margin-bottom: 16px;
}

.hint {
  margin: 0 0 16px;
  color: var(--fc-text-secondary);
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
