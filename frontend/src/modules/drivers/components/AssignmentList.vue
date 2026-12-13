<script setup lang="ts">
import { NButton } from 'naive-ui'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { formatDate, formatDateTime } from '@/shared/utils/dates'

import type { VehicleAssignment } from '../types'

// The assignments of a driver (naming the vehicles) or of a vehicle (naming the drivers), in the API's order: current
// ones first, each with End, and who assigned and ended it (nobody when the system did)
// and when, to the second: the two dates can be earlier days, entered afterwards.
defineProps<{ assignments: VehicleAssignment[]; names: 'vehicle' | 'driver' }>()
defineEmits<{ end: [assignment: VehicleAssignment] }>()

const { t } = useI18n()
const auth = useAuthStore()
</script>

<template>
  <ul class="list" data-test="assignments">
    <li v-for="a in assignments" :key="a.id" class="item" data-test="assignment">
      <div class="text">
        <template v-if="names === 'vehicle'">
          <RouterLink
            v-if="auth.hasPermission('vehicle:read')"
            :to="{ name: 'vehicle', params: { vehicleId: a.vehicle.id } }"
            class="link mono"
            >{{ a.vehicle.plate }}</RouterLink
          >
          <span v-else class="mono">{{ a.vehicle.plate }}</span>
        </template>
        <RouterLink
          v-else
          :to="{ name: 'driver', params: { driverId: a.driver.id } }"
          class="link"
          >{{ a.driver.name }}</RouterLink
        >
        <span class="dates">{{
          a.endDate
            ? t('drivers.assignments.ended', {
                from: formatDate(a.startDate),
                to: formatDate(a.endDate),
              })
            : t('drivers.assignments.current', { from: formatDate(a.startDate) })
        }}</span>
        <span class="people" data-test="assigned-by">{{
          t('drivers.assignments.assignedBy', {
            name: a.assignedBy?.displayName ?? t('app.system'),
            time: formatDateTime(a.assignedAt),
          })
        }}</span>
        <span v-if="a.endedAt" class="people" data-test="ended-by">{{
          t('drivers.assignments.endedBy', {
            name: a.endedBy?.displayName ?? t('app.system'),
            time: formatDateTime(a.endedAt),
          })
        }}</span>
      </div>
      <NButton
        v-if="!a.endDate && auth.hasPermission('vehicle:assign')"
        size="small"
        :aria-label="
          t('drivers.assignments.endFor', { driver: a.driver.name, plate: a.vehicle.plate })
        "
        data-test="end-assignment"
        @click="$emit('end', a)"
        >{{ t('drivers.assignments.end') }}</NButton
      >
    </li>
  </ul>
</template>

<style scoped>
.list {
  margin: 0;
  padding: 0;
  list-style: none;
}

.item {
  display: flex;
  gap: 12px;
  align-items: center;
  justify-content: space-between;
  padding: 8px 0;
}

.item + .item {
  border-top: 1px solid var(--fc-border);
}

.text {
  display: flex;
  flex-wrap: wrap;
  gap: 4px 12px;
  align-items: baseline;
  min-width: 0;
  overflow-wrap: anywhere;
}

.link {
  min-width: 0;
  color: var(--fc-primary);
}

.mono {
  font-family: var(--fc-font-mono);
}

.dates,
.people {
  color: var(--fc-text-secondary);
}
</style>
