<script setup lang="ts">
import { NAlert, NButton, NCard, NDivider, NForm, NFormItem, NInput } from 'naive-ui'
import { onMounted, reactive, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'

import { errorStatus, fieldErrors as apiFieldErrors } from '@/shared/api/errors'

import { getDemoAccounts, type DemoAccount, type LoginRequest } from '../api/auth'
import DemoAccountList from '../components/DemoAccountList.vue'
import { useAuthStore } from '../store/auth'

const { t } = useI18n()
const router = useRouter()
const auth = useAuthStore()

const form = reactive<LoginRequest>({ email: '', password: '' })
const fieldErrors = reactive<Partial<Record<keyof LoginRequest, string>>>({})
const error = ref<string | null>(null)
const signingIn = ref(false)
const signingInEmail = ref<string | null>(null)

// Demo mode (FR-A4): the list is shown only when the API has one; 404 means demo mode is off.
const demoAccounts = ref<DemoAccount[]>([])
const demoMode = ref(true)
const demoLoading = ref(false)
const demoFailed = ref(false)

async function loadDemoAccounts() {
  demoLoading.value = true
  demoFailed.value = false
  try {
    demoAccounts.value = await getDemoAccounts()
    // SPEC 2.2 starts the demo as the Org Admin of the first organisation.
    const first = demoAccounts.value.find((a) => a.organisation !== null)
    if (first && form.email === '') {
      form.email = first.email
      form.password = first.password
    }
  } catch (e) {
    if (errorStatus(e) === 404) {
      demoMode.value = false
    } else {
      demoFailed.value = true
    }
  } finally {
    demoLoading.value = false
  }
}

async function signIn(request: LoginRequest) {
  error.value = null
  fieldErrors.email = undefined
  fieldErrors.password = undefined
  signingIn.value = true
  try {
    await auth.login(request)
    await router.push({ name: 'home' })
  } catch (e) {
    showError(e)
  } finally {
    signingIn.value = false
    signingInEmail.value = null
  }
}

function signInAs(account: DemoAccount) {
  form.email = account.email
  form.password = account.password
  signingInEmail.value = account.email
  void signIn({ email: account.email, password: account.password })
}

function showError(e: unknown) {
  const status = errorStatus(e)
  if (status === 401) {
    error.value = t('auth.login.wrongCredentials')
    return
  }
  if (status === 400) {
    for (const [key, message] of Object.entries(apiFieldErrors(e))) {
      const field = key.toLowerCase()
      if (field === 'email' || field === 'password') {
        fieldErrors[field] = message
      } else {
        error.value = message
      }
    }
    return
  }
  error.value = t('auth.login.unreachable')
}

onMounted(loadDemoAccounts)
</script>

<template>
  <NCard class="login" :title="t('auth.login.title')">
    <NAlert v-if="demoMode" type="info" class="wake-up" data-test="wake-up-note">
      {{ t('auth.login.wakeUp') }}
    </NAlert>
    <NForm :model="form" @submit.prevent="signIn({ ...form })">
      <NFormItem
        :label="t('auth.login.email')"
        path="email"
        :validation-status="fieldErrors.email ? 'error' : undefined"
        :feedback="fieldErrors.email"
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
      >
        <NInput
          v-model:value="form.password"
          type="password"
          show-password-on="click"
          :input-props="{ autocomplete: 'current-password', name: 'password' }"
          data-test="password"
        />
      </NFormItem>
      <NAlert v-if="error" type="error" class="error" data-test="login-error">{{ error }}</NAlert>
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
    <template v-if="demoMode">
      <NDivider />
      <DemoAccountList
        :accounts="demoAccounts"
        :loading="demoLoading"
        :failed="demoFailed"
        :selected-email="form.email"
        :signing-in-email="signingInEmail"
        :busy="signingIn"
        @sign-in="signInAs"
        @retry="loadDemoAccounts"
      />
    </template>
  </NCard>
</template>

<style scoped>
.login {
  width: 100%;
  max-width: 440px;
  margin: auto;
}

.wake-up,
.error {
  margin-bottom: 16px;
}
</style>
