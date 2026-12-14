<script setup lang="ts">
import { breakpointsTailwind, useBreakpoints } from '@vueuse/core'
import {
  NAlert,
  NButton,
  NCard,
  NDivider,
  NForm,
  NFormItem,
  NInput,
  type FormInst,
  type FormRules,
} from 'naive-ui'
import { onMounted, reactive, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'

import { errorStatus, problemCode } from '@/shared/api/errors'
import { useForm } from '@/shared/composables/useForm'
import DemoBanner from '@/shared/components/DemoBanner.vue'
import { safeRedirect } from '@/shared/utils/redirect'

import type { DemoAccount, LoginRequest } from '../api/auth'
import BrandPanel from '../components/BrandPanel.vue'
import DemoAccountList from '../components/DemoAccountList.vue'
import { useDemoAccounts } from '../composables/useDemoAccounts'
import { useAuthStore } from '../store/auth'

const { t } = useI18n()
const router = useRouter()
const route = useRoute()
const auth = useAuthStore()

// docs/design-system.md 7.1: from lg (1024 px) two columns, the brand panel left; below, one column with
// the form first. The DOM follows the order on screen, so the keyboard and screen readers do too.
const wide = useBreakpoints(breakpointsTailwind).greaterOrEqual('lg')

const formRef = ref<FormInst | null>(null)
const form = reactive<LoginRequest>({ email: '', password: '' })
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm([
  'email',
  'password',
] as const)
const signingIn = ref(false)
const signingInEmail = ref<string | null>(null)

// The same rules as the API's LoginRequestValidator: both required; email at most 254 characters
// (UserFields.EmailMaxLength), password at most 256 (LoginRequest.PasswordMaxLength).
const rules: FormRules = {
  email: [
    { required: true, message: t('auth.login.emailRequired'), trigger: ['blur', 'input'] },
    { max: 254, message: t('auth.login.tooLong', { max: 254 }), trigger: ['blur', 'input'] },
  ],
  password: [
    { required: true, message: t('auth.login.passwordRequired'), trigger: ['blur', 'input'] },
    { max: 256, message: t('auth.login.tooLong', { max: 256 }), trigger: ['blur', 'input'] },
  ],
}

const demo = useDemoAccounts()

async function loadDemoAccounts() {
  await demo.load()
  // The API lists the account the demo starts with first (SPEC 2.2: the Org Admin of the first
  // organisation; DemoAccounts.All), so the form is filled with it unless the visitor has typed.
  const first = demo.accounts.value[0]
  if (first && form.email === '') {
    form.email = first.email
    form.password = first.password
  }
}

async function submitForm() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is missing; nothing is sent.
  }
  await signIn({ ...form })
}

async function signIn(request: LoginRequest) {
  clearErrors()
  signingIn.value = true
  try {
    await auth.login(request)
    // Back to the page that sent the visitor here (the route guard), if it is a page of this app.
    await router.push(safeRedirect(route.query.redirect, router) ?? { name: 'dashboard' })
  } catch (e) {
    if (errorStatus(e) === 401) {
      formError.value = t('auth.login.wrongCredentials')
    } else if (problemCode(e) === 'organisation-suspended') {
      // The right password, but the organisation is suspended or cancelled (specs/auth.md, FR-A1).
      formError.value = t('auth.login.organisationSuspended')
    } else if (errorStatus(e) === 429) {
      // The sign-in rate limit (FR-A1): the window is one minute.
      formError.value = t('auth.login.tooManyAttempts')
    } else if (!showServerErrors(e)) {
      formError.value = t(
        errorStatus(e) === undefined ? 'auth.login.unreachable' : 'auth.login.failed',
      )
    }
  } finally {
    signingIn.value = false
    signingInEmail.value = null
  }
}

// One click: the demo account's own email and password, which are valid by construction.
function signInAs(account: DemoAccount) {
  form.email = account.email
  form.password = account.password
  signingInEmail.value = account.email
  void signIn({ email: account.email, password: account.password })
}

onMounted(loadDemoAccounts)
</script>

<template>
  <div class="page">
    <DemoBanner v-if="demo.demoMode.value" detail />
    <div class="sign-in" :class="{ wide }" data-test="sign-in-page">
      <BrandPanel v-if="wide" />
      <NCard :title="t('auth.login.title')" data-test="login-form">
        <NAlert v-if="demo.demoMode.value" type="info" class="wake-up" data-test="wake-up-note">
          {{ t('auth.login.wakeUp') }}
        </NAlert>
        <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="submitForm">
          <NFormItem
            :label="t('auth.login.email')"
            path="email"
            :validation-status="fieldErrors.email ? 'error' : undefined"
            :feedback="fieldErrors.email"
            data-test="email-item"
          >
            <NInput
              v-model:value="form.email"
              :input-props="{ type: 'email', autocomplete: 'username', name: 'email' }"
              data-test="email"
            />
          </NFormItem>
          <NFormItem
            :label="t('auth.login.password')"
            path="password"
            :validation-status="fieldErrors.password ? 'error' : undefined"
            :feedback="fieldErrors.password"
            data-test="password-item"
          >
            <NInput
              v-model:value="form.password"
              type="password"
              show-password-on="click"
              :input-props="{ autocomplete: 'current-password', name: 'password' }"
              data-test="password"
            />
          </NFormItem>
          <NAlert v-if="formError" type="error" class="error" data-test="login-error">
            {{ formError }}
          </NAlert>
          <NButton
            type="primary"
            attr-type="submit"
            block
            :loading="signingIn && signingInEmail === null"
            :disabled="signingIn"
            data-test="sign-in"
          >
            {{ t('auth.login.signIn') }}
          </NButton>
        </NForm>
        <template v-if="demo.demoMode.value">
          <NDivider />
          <DemoAccountList
            :accounts="demo.accounts.value"
            :loading="demo.loading.value"
            :failed="demo.failed.value"
            :selected-email="form.email"
            :signing-in-email="signingInEmail"
            :busy="signingIn"
            @sign-in="signInAs"
            @retry="loadDemoAccounts"
          />
        </template>
      </NCard>
      <BrandPanel v-if="!wide" />
    </div>
  </div>
</template>

<style scoped>
.page {
  display: flex;
  flex-direction: column;
  gap: 16px;
  width: 100%;
}

.page > .demo-banner {
  position: sticky;
  top: 0;
  z-index: 1;
}

.sign-in {
  display: grid;
  grid-template-columns: minmax(0, 440px);
  justify-content: center;
  gap: 24px;
  width: 100%;
  margin: auto;
}

.sign-in.wide {
  grid-template-columns: minmax(0, 480px) minmax(0, 440px);
  gap: 32px;
}

.wake-up,
.error {
  margin-bottom: 16px;
}
</style>
