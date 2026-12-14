<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate, formatDateTime } from '@/shared/utils/dates'

import { formatNumber } from '../format'
import type { LogEntry } from '../types'

// What an entry is: its type, what its own fields say, and who was paid, paid it and wrote it down.
const props = defineProps<{ entry: LogEntry }>()
const { t } = useI18n()
const auth = useAuthStore()

const name = computed(() => {
  const e = props.entry
  if (e.type === 'compliance' && e.obligationCode)
    return t('logEntries.summary.compliance', { name: t(`logEntries.records.${e.obligationCode}`) })
  return e.title ?? t(`logEntries.types.${e.type}`)
})
const facts = computed(() => {
  const e = props.entry
  return [
    e.litres !== null && t('logEntries.summary.litres', { value: formatNumber(e.litres) }),
    e.isFullTank && t('logEntries.summary.fullTank'),
    e.kwh !== null && t('logEntries.summary.kwh', { value: formatNumber(e.kwh) }),
    e.chargingPlace && t(`logEntries.chargingPlaces.${e.chargingPlace}`),
    e.odometerKm !== null && t('logEntries.summary.km', { value: formatNumber(e.odometerKm) }),
    e.nextServiceDate && t('logEntries.summary.next', { when: formatDate(e.nextServiceDate) }),
    e.nextServiceKm !== null &&
      t('logEntries.summary.next', {
        when: t('logEntries.summary.km', { value: formatNumber(e.nextServiceKm) }),
      }),
  ].filter(Boolean)
})
const people = computed(() => {
  const e = props.entry
  return [
    e.supplier,
    e.paymentMethod === 'personal' && t('logEntries.paidPersonally'),
    t('logEntries.addedBy', {
      name: e.addedBy?.displayName ?? t('app.system'),
      time: formatDateTime(e.addedAt),
    }),
  ].filter(Boolean)
})
</script>

<template>
  <span class="summary">
    <strong data-test="entry-name">{{ name }}</strong>
    <span v-if="entry.description" class="text">{{ entry.description }}</span>
    <span v-if="facts.length" class="secondary">{{ facts.join(' · ') }}</span>
    <span v-if="entry.notes" class="text secondary">{{ entry.notes }}</span>
    <span class="secondary">{{ people.join(' · ') }}</span>
    <!-- Only where one could have been added. -->
    <span v-if="auth.filesEnabled && entry.amount !== null && entry.files.length === 0">
      <StatusTag :label="t('logEntries.noReceipt')" type="default" data-test="no-receipt" />
    </span>
  </span>
</template>

<style scoped>
.summary {
  display: grid;
  gap: 2px;
}

.text {
  font-weight: normal;
  white-space: pre-wrap;
}

.summary > * {
  overflow-wrap: anywhere;
}

.secondary {
  font-weight: normal;
  color: var(--fc-text-secondary);
}
</style>
