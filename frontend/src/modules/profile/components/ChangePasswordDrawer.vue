<script setup lang="ts">
import {
  NAlert,
  NButton,
  NForm,
  NFormItem,
  NInput,
  type FormInst,
  type FormItemRule,
  type FormRules,
} from 'naive-ui'
import { reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import FormDrawer from '@/shared/components/FormDrawer.vue'
import { errorStatus } from '@/shared/api/errors'
import { useForm } from '@/shared/composables/useForm'

import { useChangePassword } from '../composables/useChangePassword'

const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ changed: [] }>()

const { t } = useI18n()
const { saving, change } = useChangePassword()

const formRef = ref<FormInst | null>(null)
const form = reactive({ currentPassword: '', newPassword: '', confirmPassword: '' })
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm([
  'currentPassword',
  'newPassword',
] as const)

// Emptied when it opens and when it closes, so no password stays in the page.
watch(show, () => {
  form.currentPassword = ''
  form.newPassword = ''
  form.confirmPassword = ''
  clearErrors()
  formRef.value?.restoreValidation()
})

// The same rules as the API's ChangePasswordRequestValidator (SPEC FR-A3): the current password given
// (NotEmpty: only white space counts as not given) and at most 256 characters; the new one 8 to 256
// characters, no rules on kinds of characters, and not the same as the current one as typed. Confirming
// the new password is checked here only: the API never sees it, it only guards against a typing slip. The length is
// `value.length`, as the API counts: Naive UI's own `min` and `max` count an emoji as one character, the API as two.
const maxLength = 256
const minLength = 8
const given = (message: string): FormItemRule => ({
  trigger: ['blur', 'input'],
  validator: (_rule, value: string) => (value.trim() !== '' ? true : new Error(message)),
})
const lengthBetween = (min: number, max: number, message: string): FormItemRule => ({
  trigger: ['blur', 'input'],
  validator: (_rule, value: string) =>
    value.length >= min && value.length <= max ? true : new Error(message),
})
const rules: FormRules = {
  currentPassword: [
    given(t('profile.password.currentRequired')),
    lengthBetween(0, maxLength, t('profile.password.tooLong', { max: maxLength })),
  ],
  newPassword: [
    given(t('profile.password.newRequired')),
    lengthBetween(
      minLength,
      maxLength,
      t('profile.password.length', { min: minLength, max: maxLength }),
    ),
    {
      trigger: ['blur', 'input'],
      validator: (_rule, value: string) =>
        value !== form.currentPassword ? true : new Error(t('profile.password.same')),
    },
  ],
  confirmPassword: [
    {
      trigger: ['blur', 'input'],
      validator: (_rule, value: string) =>
        value === form.newPassword ? true : new Error(t('profile.password.mismatch')),
    },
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
    await change({ currentPassword: form.currentPassword, newPassword: form.newPassword })
  } catch (e) {
    if (errorStatus(e) === 403) {
      // A shared account (FR-A4); the page does not offer the form to one, so this is a fallback.
      formError.value = t('profile.password.refused')
    } else if (errorStatus(e) === 429) {
      // The change-password rate limit (FR-A3): 5 a minute per account.
      formError.value = t('profile.password.tooManyAttempts')
    } else if (!showServerErrors(e)) {
      formError.value = t(
        errorStatus(e) === undefined ? 'profile.password.unreachable' : 'profile.password.failed',
      )
    }
    return
  }
  show.value = false
  emit('changed')
}
</script>

<template>
  <FormDrawer v-model:show="show" :title="t('profile.password.title')">
    <p class="intro" data-test="change-password-intro">{{ t('profile.password.intro') }}</p>
    <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="change-password-error">
        {{ formError }}
      </NAlert>
      <NFormItem
        :label="t('profile.password.current')"
        path="currentPassword"
        :validation-status="fieldErrors.currentPassword ? 'error' : undefined"
        :feedback="fieldErrors.currentPassword"
        data-test="current-password-item"
      >
        <NInput
          v-model:value="form.currentPassword"
          type="password"
          show-password-on="click"
          placeholder=""
          :input-props="{ autocomplete: 'current-password', name: 'currentPassword' }"
          data-test="current-password"
        />
      </NFormItem>
      <NFormItem
        :label="t('profile.password.new')"
        path="newPassword"
        :validation-status="fieldErrors.newPassword ? 'error' : undefined"
        :feedback="fieldErrors.newPassword"
        data-test="new-password-item"
      >
        <NInput
          v-model:value="form.newPassword"
          type="password"
          show-password-on="click"
          placeholder=""
          :input-props="{ autocomplete: 'new-password', name: 'newPassword' }"
          data-test="new-password"
        />
      </NFormItem>
      <NFormItem
        :label="t('profile.password.confirm')"
        path="confirmPassword"
        data-test="confirm-password-item"
      >
        <NInput
          v-model:value="form.confirmPassword"
          type="password"
          show-password-on="click"
          placeholder=""
          :input-props="{ autocomplete: 'new-password', name: 'confirmPassword' }"
          data-test="confirm-password"
        />
      </NFormItem>
      <div class="actions">
        <NButton :disabled="saving" data-test="change-password-cancel" @click="show = false">
          {{ t('profile.password.cancel') }}
        </NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving"
          data-test="change-password-submit"
        >
          {{ t('profile.password.submit') }}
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
