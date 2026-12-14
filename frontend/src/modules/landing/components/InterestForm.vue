<script setup lang="ts">
import { useClipboard } from '@vueuse/core'
import {
  NAlert,
  NButton,
  NCard,
  NForm,
  NFormItem,
  NInput,
  NSelect,
  type FormInst,
  type FormRules,
} from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { currentMethods, interestDraft, vehicleRanges, type Interest } from '../interest'

// Early Access interest. No address has been approved to receive it (specs/landing.md), so this writes
// the visitor's message for them to copy, says that nothing was sent, and has no working Send button.
const { t } = useI18n()

const formRef = ref<FormInst | null>(null)
const form = reactive<Interest>({ organisation: '', email: '', vehicles: null, method: null })
const draft = ref('')
// An older draft does not stay beside changed answers.
watch(form, () => (draft.value = ''))

const required = { required: true, message: t('landing.interest.required'), trigger: ['blur'] }
const rules: FormRules = {
  organisation: [{ ...required, whitespace: true }],
  email: [
    required,
    { type: 'email', message: t('landing.interest.emailInvalid'), trigger: ['blur'] },
  ],
  vehicles: [required],
}
const rangeOptions = vehicleRanges.map((value) => ({
  value,
  label: t(`landing.interest.ranges.${value}`),
}))
const methodOptions = currentMethods.map((value) => ({
  value,
  label: t(`landing.interest.methods.${value}`),
}))

async function prepare() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is missing.
  }
  draft.value = interestDraft(t, form)
}

const { copy, copied, isSupported } = useClipboard({ source: draft, legacy: true })
const copyLabel = computed(() =>
  t(copied.value ? 'landing.interest.copied' : 'landing.interest.copy'),
)
</script>

<template>
  <NCard data-test="interest-form">
    <p class="purpose">{{ t('landing.interest.purpose') }}</p>
    <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="prepare">
      <NFormItem :label="t('landing.interest.organisation')" path="organisation">
        <NInput
          v-model:value="form.organisation"
          :maxlength="100"
          placeholder=""
          :input-props="{ autocomplete: 'organization' }"
          data-test="interest-organisation"
        />
      </NFormItem>
      <NFormItem :label="t('landing.interest.email')" path="email">
        <NInput
          v-model:value="form.email"
          :maxlength="254"
          placeholder=""
          :input-props="{ type: 'email', autocomplete: 'email' }"
          data-test="interest-email"
        />
      </NFormItem>
      <NFormItem :label="t('landing.interest.vehicles')" path="vehicles">
        <NSelect
          v-model:value="form.vehicles"
          :options="rangeOptions"
          :placeholder="t('landing.interest.choose')"
          data-test="interest-vehicles"
        />
      </NFormItem>
      <NFormItem :label="t('landing.interest.methodOptional')" path="method">
        <NSelect
          v-model:value="form.method"
          :options="methodOptions"
          clearable
          :placeholder="t('landing.interest.choose')"
          data-test="interest-method"
        />
      </NFormItem>
      <div class="buttons">
        <NButton type="primary" attr-type="submit" data-test="interest-prepare">
          {{ t('landing.interest.prepare') }}
        </NButton>
        <NButton disabled data-test="interest-send">{{ t('landing.interest.send') }}</NButton>
      </div>
      <p class="purpose">{{ t('landing.interest.notOpen') }}</p>
    </NForm>
    <div v-if="draft" class="draft" role="status" data-test="interest-draft">
      <NAlert type="warning" :title="t('landing.interest.notSentTitle')">
        {{ t('landing.interest.notSent') }}
      </NAlert>
      <pre data-test="interest-text">{{ draft }}</pre>
      <NButton v-if="isSupported" data-test="interest-copy" @click="copy()">{{
        copyLabel
      }}</NButton>
    </div>
  </NCard>
</template>

<style scoped>
.purpose {
  margin: 0 0 16px;
  color: var(--fc-text-secondary);
}

.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 8px;
}

.draft {
  display: grid;
  gap: 12px;
  justify-items: start;
}

pre {
  box-sizing: border-box;
  width: 100%;
  margin: 0;
  padding: 12px;
  border: 1px solid var(--fc-border);
  border-radius: 6px;
  background: var(--fc-surface-raised);
  font-family: inherit;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}
</style>
