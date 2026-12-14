<script setup lang="ts">
import { NButton, NCard } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate, today } from '@/shared/utils/dates'

import { formatDue, formatKm } from '../format'
import { complianceStatusType } from '../status'
import { obligationCodes, oldReadingDays, type DueItem, type Vehicle } from '../types'

// What is due, why, and the next step: for an item that is not OK, the button opens the form that answers it.
const props = defineProps<{ vehicle: Vehicle; canAddRecords: boolean }>()
const emit = defineEmits<{ addRecord: [obligationCode: string]; addReading: [] }>()
const { t } = useI18n()

// The latest reading with its day in the organisation's time zone. The app never works out a reading for today, so it
// says which day's it counts from, and when that is long ago.
const reading = computed(() => {
  const latest = props.vehicle.odometer
  if (!latest) return null
  const day = today(undefined, new Date(latest.recordedAt))
  const days = Math.round((Date.parse(today()) - Date.parse(day)) / 86_400_000)
  return { km: Number(latest.readingKm), date: formatDate(day), days }
})

const distance = (item: DueItem) => {
  if (item.dueOdometerKm === null || !reading.value) return null
  const left = Number(item.dueOdometerKm) - reading.value.km
  const values = { km: formatKm(t, Math.abs(left)), date: reading.value.date }
  return t(left > 0 ? 'vehicles.detail.due.left' : 'vehicles.detail.due.past', values)
}
const oldReading = (item: DueItem) =>
  item.dueOdometerKm !== null && (reading.value?.days ?? 0) > oldReadingDays

// An end reading without any odometer reading: the licence is there, the reading is what is missing.
const needsReading = (item: DueItem) => item.dueOdometerKm !== null && !reading.value
const needsRecord = (item: DueItem) =>
  item.status !== 'ok' &&
  !needsReading(item) &&
  (obligationCodes as readonly string[]).includes(item.obligationCode)
</script>

<template>
  <NCard :title="t('vehicles.detail.sections.dueItems')" size="small">
    <p v-if="vehicle.dueItems.length === 0" class="none" data-test="no-due-items">
      {{ t('vehicles.detail.noDueItems') }}
    </p>
    <ul v-else class="list" data-test="due-items">
      <!-- Each limit on its own: a date or a reading, never compared with each other (FR-C3a). -->
      <li v-for="item in vehicle.dueItems" :key="item.id" class="item" data-test="due-item">
        <div class="line">
          <strong>{{ item.obligationName }}</strong>
          <StatusTag
            :label="t(`vehicles.complianceStatuses.${item.status}`)"
            :type="complianceStatusType[item.status] ?? 'default'"
          />
          <span class="num">{{ formatDue(t, item) }}</span>
        </div>
        <p v-if="distance(item)" data-test="due-distance">{{ distance(item) }}</p>
        <p class="secondary">{{ item.reason }}</p>
        <p v-if="oldReading(item)" class="old" data-test="due-old-reading">
          {{ t('vehicles.detail.due.oldReading', { days: reading?.days }) }}
        </p>
        <a
          :href="item.rule.sourceUrl"
          target="_blank"
          rel="noopener noreferrer"
          data-test="due-source"
        >
          {{ t('vehicles.detail.due.source', { date: formatDate(item.rule.sourceCheckedOn) }) }}
        </a>
        <div v-if="canAddRecords" class="buttons">
          <NButton
            v-if="needsRecord(item)"
            size="small"
            data-test="due-add-record"
            @click="emit('addRecord', item.obligationCode)"
          >
            {{
              t('vehicles.detail.due.addRecord', {
                record: t(`vehicles.obligations.${item.obligationCode}`),
              })
            }}
          </NButton>
          <NButton
            v-if="needsReading(item) || oldReading(item)"
            size="small"
            data-test="due-add-reading"
            @click="emit('addReading')"
          >
            {{ t('vehicles.write.addReading') }}
          </NButton>
        </div>
      </li>
    </ul>
    <p class="secondary basis" data-test="due-basis">{{ t('vehicles.detail.due.basis') }}</p>
  </NCard>
</template>

<style scoped>
.list {
  display: grid;
  gap: 12px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.item + .item {
  padding-top: 12px;
  border-top: 1px solid var(--fc-border);
}

.line {
  display: flex;
  flex-wrap: wrap;
  gap: 4px 12px;
  align-items: center;
}

p {
  margin: 0;
}

.secondary,
.none {
  color: var(--fc-text-secondary);
}

.old {
  color: var(--fc-warning);
}

.basis {
  margin-top: 12px;
}

.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.buttons > * {
  margin-top: 8px;
}

.num {
  white-space: nowrap;
}
</style>
