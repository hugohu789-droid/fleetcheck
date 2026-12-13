<script setup lang="ts">
import { breakpointsTailwind, useBreakpoints } from '@vueuse/core'
import { NCard, NDescriptions, NDescriptionsItem } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import { formatDate } from '@/shared/utils/dates'

import { formatKm } from '../format'
import type { Vehicle } from '../types'

const props = defineProps<{ vehicle: Vehicle }>()
const { t } = useI18n()

// Two columns of fields from 768 px, one on a phone.
const wide = useBreakpoints(breakpointsTailwind).greaterOrEqual('md')
const columns = computed(() => (wide.value ? 2 : 1))
// Labels quieter than the values they name.
const labelStyle = { color: 'var(--fc-text-secondary)' }

// From the latest service entry: a date, a reading, or both, each on its own (FR-C3a).
const nextService = computed(() =>
  [
    props.vehicle.nextServiceDate && formatDate(props.vehicle.nextServiceDate),
    props.vehicle.nextServiceKm !== null && formatKm(t, props.vehicle.nextServiceKm),
  ].filter(Boolean),
)

const dateOrNone = (date: string | null) => (date ? formatDate(date) : t('vehicles.detail.none'))
const odometer = computed(() =>
  props.vehicle.odometer
    ? formatKm(t, props.vehicle.odometer.readingKm)
    : t('vehicles.detail.none'),
)
</script>

<template>
  <NCard :title="t('vehicles.detail.sections.details')" size="small">
    <NDescriptions :column="columns" label-placement="top" :label-style="labelStyle">
      <NDescriptionsItem :label="t('vehicles.detail.fields.vin')">
        <span class="mono wrap" data-test="vin">{{
          vehicle.vin ?? t('vehicles.detail.none')
        }}</span>
      </NDescriptionsItem>
      <NDescriptionsItem :label="t('vehicles.detail.fields.jurisdiction')">
        {{ vehicle.jurisdictionCode }}
      </NDescriptionsItem>
      <NDescriptionsItem :label="t('vehicles.detail.fields.use')">
        {{ t(`vehicles.uses.${vehicle.use}`) }}
      </NDescriptionsItem>
      <NDescriptionsItem :label="t('vehicles.detail.fields.fuelType')">
        {{ t(`vehicles.fuelTypes.${vehicle.fuelType}`) }}
      </NDescriptionsItem>
      <NDescriptionsItem :label="t('vehicles.detail.fields.gvm')">
        <span class="num"
          >{{ new Intl.NumberFormat('en-NZ').format(Number(vehicle.gvmKg)) }} kg</span
        >
      </NDescriptionsItem>
      <NDescriptionsItem :label="t('vehicles.detail.fields.odometer')">
        <span class="num" data-test="odometer">{{ odometer }}</span>
      </NDescriptionsItem>
      <NDescriptionsItem v-if="nextService.length" :label="t('vehicles.detail.fields.nextService')">
        <span data-test="next-service">{{ nextService.join(t('vehicles.detail.orAt')) }}</span>
      </NDescriptionsItem>
      <NDescriptionsItem :label="t('vehicles.detail.fields.firstRegisteredNz')">
        <span class="num">{{ dateOrNone(vehicle.firstRegisteredNz) }}</span>
      </NDescriptionsItem>
      <NDescriptionsItem :label="t('vehicles.detail.fields.firstRegisteredAnywhere')">
        <span class="num">{{ dateOrNone(vehicle.firstRegisteredAnywhere) }}</span>
      </NDescriptionsItem>
    </NDescriptions>
  </NCard>
</template>

<style scoped>
/* Equal columns, so the fields line up. */
:deep(.n-descriptions-table) {
  table-layout: fixed;
}

.mono {
  font-family: var(--fc-font-mono);
}

.num {
  white-space: nowrap;
}

/* A VIN breaks rather than push the page wider than a phone. */
.wrap {
  overflow-wrap: anywhere;
}
</style>
