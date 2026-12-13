<script setup lang="ts">
import { NDatePicker, NSelect } from 'naive-ui'
import { computed, onMounted } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import { useChoices } from '@/shared/composables/useChoices'
import { pickedDay } from '@/shared/utils/dates'

import { findVehicles, getPlate } from '../api/logEntries'
import { costTypes, maintenanceTypes, paymentMethods, type Menu } from '../types'

export type FilterKey = 'vehicleId' | 'type' | 'from' | 'to' | 'paymentMethod'

// The filters of the Costs and Maintenance pages; their values are in the URL (useTable).
const props = defineProps<{ menu: Menu; filters: Partial<Record<FilterKey, string>> }>()
const emit = defineEmits<{ change: [key: FilterKey, value: string | undefined] }>()

const { t } = useI18n()
const auth = useAuthStore()
const vehicles = useChoices(findVehicles)
onMounted(async () => {
  const chosen = props.filters.vehicleId
  // A shared address names the vehicle by its ID. One the user cannot see matches nothing, and keeps its ID as text.
  const label = chosen ? await getPlate(chosen).catch(() => chosen) : ''
  vehicles.start(chosen ? { value: chosen, label } : undefined)
})

// Costs also lists the maintenance entries that cost something, for a user who may read both.
const typeOptions = computed(() => {
  const maintenance = auth.hasPermission('maintenance:read') ? maintenanceTypes : []
  const types =
    props.menu === 'maintenance' ? maintenanceTypes : [...costTypes, 'compliance', ...maintenance]
  return types.map((value) => ({ value, label: t(`logEntries.types.${value}`) }))
})
const paymentOptions = paymentMethods.map((value) => ({
  value,
  label: t(`logEntries.paymentMethods.${value}`),
}))
const set = (key: FilterKey, value: string | null) => emit('change', key, value ?? undefined)
const beforeFrom = (day: number) =>
  Boolean(props.filters.from && pickedDay(day) < props.filters.from)
const afterTo = (day: number) => Boolean(props.filters.to && pickedDay(day) > props.filters.to)
</script>

<template>
  <div class="filters">
    <NSelect
      :value="filters.vehicleId ?? null"
      filterable
      remote
      clearable
      :placeholder="t('logEntries.filters.vehicle')"
      :options="vehicles.options.value"
      :loading="vehicles.loading.value"
      :input-props="{ 'aria-label': t('logEntries.filters.vehicle') }"
      class="vehicle"
      data-test="filter-vehicle"
      @search="vehicles.search"
      @update:value="(v: string | null) => set('vehicleId', v)"
    />
    <NSelect
      :value="filters.type ?? null"
      clearable
      :placeholder="t('logEntries.filters.type')"
      :options="typeOptions"
      :input-props="{ 'aria-label': t('logEntries.filters.type') }"
      class="select"
      data-test="filter-type"
      @update:value="(v: string | null) => set('type', v)"
    />
    <NDatePicker
      :formatted-value="filters.from ?? null"
      value-format="yyyy-MM-dd"
      type="date"
      clearable
      :placeholder="t('logEntries.filters.from')"
      :input-props="{ 'aria-label': t('logEntries.filters.from') }"
      :is-date-disabled="afterTo"
      class="select"
      data-test="filter-from"
      @update:formatted-value="(v: string | null) => set('from', v)"
    />
    <NDatePicker
      :formatted-value="filters.to ?? null"
      value-format="yyyy-MM-dd"
      type="date"
      clearable
      :placeholder="t('logEntries.filters.to')"
      :input-props="{ 'aria-label': t('logEntries.filters.to') }"
      :is-date-disabled="beforeFrom"
      class="select"
      data-test="filter-to"
      @update:formatted-value="(v: string | null) => set('to', v)"
    />
    <NSelect
      :value="filters.paymentMethod ?? null"
      clearable
      :placeholder="t('logEntries.filters.paymentMethod')"
      :options="paymentOptions"
      :input-props="{ 'aria-label': t('logEntries.filters.paymentMethod') }"
      class="select"
      data-test="filter-payment"
      @update:value="(v: string | null) => set('paymentMethod', v)"
    />
  </div>
</template>

<style scoped>
.filters {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  margin-bottom: 16px;
}

.vehicle {
  flex: 1 1 220px;
  max-width: 320px;
}

.select {
  flex: 0 1 170px;
  min-width: 140px;
}

/* On a phone two beside each other, so the list starts higher. */
@media (width < 768px) {
  .vehicle {
    flex-basis: 100%;
    max-width: none;
  }

  .select {
    flex: 1 1 140px;
  }
}
</style>
