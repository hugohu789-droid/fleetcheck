<script setup lang="ts">
import { NButton, NCard } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import { FilesButton } from '@/modules/files'
import { formatMoney } from '@/modules/logEntries'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate, formatDateTime } from '@/shared/utils/dates'

import { formatDue, formatKm } from '../format'
import { complianceStatusType } from '../status'
import type { ComplianceRecord, Vehicle } from '../types'

// `canAddRecords`: also adds and removes the records' photos.
defineProps<{ vehicle: Vehicle; canAddRecords: boolean }>()
const emit = defineEmits<{
  addCost: [record: ComplianceRecord]
  files: [record: ComplianceRecord]
}>()
const { t } = useI18n()

/** The name, or "System" for what nobody signed in added: the demo data, an import. */
const addedBy = (person: ComplianceRecord['addedBy'], at: string) =>
  t('vehicles.detail.addedBy', {
    name: person?.displayName ?? t('app.system'),
    time: formatDateTime(at),
  })
const place = (record: ComplianceRecord) =>
  [record.placeName, record.placeAddress].filter(Boolean).join(', ')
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
        <p class="secondary">{{ item.reason }}</p>
        <a
          :href="item.rule.sourceUrl"
          target="_blank"
          rel="noopener noreferrer"
          data-test="due-source"
        >
          {{ t('vehicles.detail.due.source', { date: formatDate(item.rule.sourceCheckedOn) }) }}
        </a>
      </li>
    </ul>
  </NCard>

  <NCard :title="t('vehicles.detail.sections.records')" size="small">
    <p v-if="vehicle.records.length === 0" class="none" data-test="no-records">
      {{ t('vehicles.detail.noRecords') }}
    </p>
    <ul v-else class="list" data-test="records">
      <li v-for="record in vehicle.records" :key="record.id" class="item" data-test="record">
        <div class="line">
          <strong>{{ t(`vehicles.obligations.${record.obligationCode}`) }}</strong>
          <StatusTag
            v-if="record.result === 'failed'"
            :label="t('vehicles.inspectionResults.failed')"
            type="error"
            data-test="record-failed"
          />
          <span v-if="record.certificateNumber" class="mono">{{ record.certificateNumber }}</span>
        </div>
        <div class="line secondary">
          <span class="num">
            {{ t('vehicles.detail.record.issuedOn', { date: formatDate(record.issuedOn) }) }}
          </span>
          <!-- RUC ends at an odometer reading; the others at a printed expiry date (FR-C3a). -->
          <span v-if="record.expiryDate" class="num">
            {{ t('vehicles.detail.record.expires', { date: formatDate(record.expiryDate) }) }}
          </span>
          <span v-else-if="record.endOdometerKm !== null" class="num">
            {{ t('vehicles.detail.record.endsAt', { km: formatKm(t, record.endOdometerKm) }) }}
          </span>
          <span v-if="record.odometerKm !== null" class="num">
            {{ t('vehicles.detail.record.odometer', { km: formatKm(t, record.odometerKm) }) }}
          </span>
          <span
            v-if="record.amount !== null && record.currency"
            class="num"
            data-test="record-amount"
          >
            {{
              t('vehicles.detail.record.cost', {
                amount: formatMoney(record.amount, record.currency),
              })
            }}
          </span>
        </div>
        <p v-if="record.failureReason" class="notes" data-test="failure-reason">
          {{ t('vehicles.detail.record.failed', { reason: record.failureReason }) }}
        </p>
        <p v-if="place(record)" class="notes secondary" data-test="record-place">
          {{ place(record) }}
        </p>
        <p v-if="record.notes" class="notes">{{ record.notes }}</p>
        <p class="secondary by" data-test="added-by">
          {{ addedBy(record.addedBy, record.addedAt) }}
        </p>
        <div class="buttons">
          <NButton
            v-if="record.canAddCost"
            size="small"
            data-test="add-cost"
            @click="emit('addCost', record)"
          >
            {{ t('vehicles.write.addCost') }}
          </NButton>
          <FilesButton
            :files="record.files"
            :can-change="canAddRecords"
            @open="emit('files', record)"
          />
        </div>
      </li>
    </ul>
  </NCard>

  <NCard :title="t('vehicles.detail.sections.readings')" size="small">
    <p v-if="vehicle.odometerReadings.length === 0" class="none" data-test="no-readings">
      {{ t('vehicles.detail.noReadings') }}
    </p>
    <ul v-else class="list" data-test="readings">
      <li
        v-for="reading in vehicle.odometerReadings"
        :key="reading.id"
        class="line item"
        data-test="reading"
      >
        <strong class="num">{{ formatKm(t, reading.readingKm) }}</strong>
        <span class="secondary">{{ t(`vehicles.readingSources.${reading.source}`) }}</span>
        <span class="secondary by" data-test="added-by">{{
          addedBy(reading.addedBy, reading.recordedAt)
        }}</span>
      </li>
    </ul>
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

.secondary,
.none {
  color: var(--fc-text-secondary);
}

.none,
.secondary,
.notes {
  margin: 0;
}

.notes {
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}

.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.buttons > * {
  margin-top: 8px;
}

.by {
  overflow-wrap: anywhere;
}

.mono {
  font-family: var(--fc-font-mono);
}

.num {
  white-space: nowrap;
}
</style>
