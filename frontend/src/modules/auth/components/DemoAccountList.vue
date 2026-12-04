<script setup lang="ts">
import { NAlert, NButton, NSpin, NTag } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import type { DemoAccount } from '../api/auth'

defineProps<{
  accounts: DemoAccount[]
  loading: boolean
  failed: boolean
  /** The email of the account the form is filled in with. */
  selectedEmail: string | null
  /** The email being signed in with from this list, while that runs. */
  signingInEmail: string | null
  /** A sign-in is running (from the list or the form): no second one starts. */
  busy: boolean
}>()

const emit = defineEmits<{
  signIn: [account: DemoAccount]
  retry: []
}>()

const { t } = useI18n()
</script>

<template>
  <section class="demo" :aria-label="t('auth.demo.title')">
    <h2 class="title">{{ t('auth.demo.title') }}</h2>
    <NSpin v-if="loading" size="small" data-test="demo-loading">
      <p class="hint">{{ t('auth.demo.loading') }}</p>
    </NSpin>
    <NAlert v-else-if="failed" type="warning" data-test="demo-error">
      {{ t('auth.demo.failed') }}
      <NButton text type="primary" data-test="demo-retry" @click="emit('retry')">
        {{ t('auth.demo.retry') }}
      </NButton>
    </NAlert>
    <ul v-else class="accounts">
      <li v-for="account in accounts" :key="account.email" data-test="demo-account">
        <div class="who">
          <span class="name">{{ account.displayName }}</span>
          <NTag
            v-if="account.email === selectedEmail"
            size="small"
            type="info"
            data-test="demo-selected"
          >
            {{ t('auth.demo.selected') }}
          </NTag>
          <span class="detail">
            {{ account.role }} · {{ account.organisation ?? t('auth.demo.platform') }}
          </span>
        </div>
        <NButton
          size="small"
          :loading="account.email === signingInEmail"
          :disabled="busy"
          :aria-label="t('auth.demo.signInAs', { name: account.displayName })"
          data-test="demo-sign-in"
          @click="emit('signIn', account)"
        >
          {{ t('auth.demo.signIn') }}
        </NButton>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.title {
  margin: 0 0 8px;
  font-size: 16px;
}

.hint {
  margin: 0;
}

.accounts {
  margin: 0;
  padding: 0;
  list-style: none;
}

.accounts li {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 8px 0;
}

.who {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 8px;
  min-width: 0;
}

.name {
  font-weight: 600;
}

.detail {
  flex-basis: 100%;
  font-size: 13px;
  opacity: 0.75;
}
</style>
