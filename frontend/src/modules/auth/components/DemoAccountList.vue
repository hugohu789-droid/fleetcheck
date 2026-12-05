<script setup lang="ts">
import { NAlert, NButton, NSpin, NTag } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import type { DemoAccount } from '../api/auth'

const props = defineProps<{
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

// docs/design-system.md 7.1: grouped by organisation, in the order the API lists them (the account the
// demo starts with first, SPEC 2.2), and "Platform" for the account with no organisation.
const groups = computed(() => {
  // Keyed by the organisation itself (null for none), so an organisation named "Platform" stays apart.
  const byOrganisation = new Map<string | null, DemoAccount[]>()
  for (const account of props.accounts) {
    const key = account.organisation ?? null
    byOrganisation.set(key, [...(byOrganisation.get(key) ?? []), account])
  }
  return [...byOrganisation].map(([organisation, accounts]) => ({
    key: organisation === null ? 'platform' : `organisation:${organisation}`,
    name: organisation ?? t('auth.demo.platform'),
    accounts,
  }))
})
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
    <template v-else>
      <section v-for="group in groups" :key="group.key" class="group" data-test="demo-group">
        <h3 class="group-name caption" data-test="demo-group-name">{{ group.name }}</h3>
        <ul class="accounts">
          <li
            v-for="account in group.accounts"
            :key="account.email"
            class="card"
            :class="{ selected: account.email === selectedEmail }"
            data-test="demo-account"
          >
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
              <span class="detail caption">{{ account.role }}</span>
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

.group + .group {
  margin-top: 12px;
}

.group-name {
  margin: 0 0 6px;
  color: var(--fc-text-secondary);
}

.accounts {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
}

/* One card per account: the whole account at a glance and its one-click sign-in. */
.card {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 10px 12px;
  border: 1px solid var(--fc-border);
  border-radius: 6px;
  background: var(--fc-surface);
}

.card.selected {
  border-color: var(--fc-primary);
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
  color: var(--fc-text-secondary);
}
</style>
