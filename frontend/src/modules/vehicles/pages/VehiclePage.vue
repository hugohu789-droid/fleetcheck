<script setup lang="ts">
import { ArrowLeft, Truck } from 'lucide-vue-next'
import { NIcon } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute } from 'vue-router'

import EmptyState from '@/shared/components/EmptyState.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'

import VehicleDetailsCard from '../components/VehicleDetailsCard.vue'
import VehicleHistoryCards from '../components/VehicleHistoryCards.vue'
import { useVehicle } from '../composables/useVehicle'
import { complianceStatusType, operationalStatusType } from '../status'

const { t } = useI18n()
const route = useRoute()
const vehicleId = computed(() => String(route.params.vehicleId))
const { vehicle, loading, failed, notFound, reload } = useVehicle(vehicleId)

const subtitle = computed(() =>
  vehicle.value
    ? t('vehicles.makeModelYear', {
        make: vehicle.value.make,
        model: vehicle.value.model,
        year: vehicle.value.year,
      })
    : undefined,
)
</script>

<template>
  <section>
    <RouterLink :to="{ name: 'vehicles' }" class="back" data-test="back-to-list">
      <NIcon aria-hidden="true"><ArrowLeft /></NIcon>
      {{ t('vehicles.detail.back') }}
    </RouterLink>
    <PageHeader :title="vehicle?.plate ?? t('vehicles.detail.title')" :subtitle="subtitle">
      <template v-if="vehicle" #actions>
        <span class="tags" data-test="vehicle-tags">
          <StatusTag
            :label="t(`vehicles.operationalStatuses.${vehicle.operationalStatus}`)"
            :type="operationalStatusType[vehicle.operationalStatus] ?? 'default'"
          />
          <StatusTag
            :label="t(`vehicles.complianceStatuses.${vehicle.complianceStatus}`)"
            :type="complianceStatusType[vehicle.complianceStatus] ?? 'default'"
          />
          <StatusTag v-if="vehicle.notRoadLegal" :label="t('vehicles.notRoadLegal')" type="error" />
        </span>
      </template>
    </PageHeader>

    <EmptyState
      v-if="notFound"
      :icon="Truck"
      :title="t('vehicles.detail.notFound')"
      :description="t('vehicles.detail.notFoundHint')"
    />
    <PageState
      v-else
      :loading="loading"
      :failed="failed"
      :empty="false"
      :empty-title="''"
      @retry="reload"
    >
      <div v-if="vehicle" class="sections" data-test="vehicle-detail">
        <VehicleDetailsCard :vehicle="vehicle" />
        <VehicleHistoryCards :vehicle="vehicle" />
      </div>
    </PageState>
  </section>
</template>

<style scoped>
.back {
  display: inline-flex;
  gap: 4px;
  align-items: center;
  margin-bottom: 8px;
  color: var(--fc-text-secondary);
  text-decoration: none;
}

.back:hover,
.back:focus-visible {
  color: var(--fc-primary);
}

.tags {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 4px;
}

.sections {
  display: grid;
  gap: 16px;
}
</style>
