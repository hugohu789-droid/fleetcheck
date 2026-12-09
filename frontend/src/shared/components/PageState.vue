<script setup lang="ts">
import { NButton, NResult, NSpin } from 'naive-ui'
import type { Component } from 'vue'
import { useI18n } from 'vue-i18n'

import EmptyState from './EmptyState.vue'

/**
 * The four states of a page that loads data (docs/frontend.md, Pages): a spinner while loading, an error
 * with a retry button, the empty state when there is nothing to show, and the content (the default slot).
 * While a reload runs over content already shown, the content stays, under the spinner.
 */
defineProps<{
  loading: boolean
  failed: boolean
  empty: boolean
  emptyTitle: string
  emptyDescription?: string
  emptyIcon?: Component
}>()
defineEmits<{ retry: [] }>()

const { t } = useI18n()
</script>

<template>
  <NResult
    v-if="failed"
    status="error"
    :title="t('common.loadFailed')"
    :description="t('common.loadFailedHint')"
    data-test="page-error"
  >
    <template #footer>
      <NButton data-test="page-retry" @click="$emit('retry')">{{ t('common.retry') }}</NButton>
    </template>
  </NResult>
  <EmptyState
    v-else-if="empty && !loading"
    :icon="emptyIcon"
    :title="emptyTitle"
    :description="emptyDescription"
  />
  <NSpin v-else :show="loading" data-test="page-loading">
    <slot />
  </NSpin>
</template>
