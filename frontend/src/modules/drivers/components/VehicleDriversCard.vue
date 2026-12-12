<script setup lang="ts">
import { NButton, NCard } from 'naive-ui'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import type { ApiSchema } from '@/shared/api/types'
import PageState from '@/shared/components/PageState.vue'
import { useLoad } from '@/shared/composables/useLoad'

import { listVehicleAssignments } from '../api/drivers'
import type { VehicleAssignment } from '../types'

import AssignDrawer from './AssignDrawer.vue'
import AssignmentList from './AssignmentList.vue'
import EndAssignmentDialog from './EndAssignmentDialog.vue'

// A vehicle's drivers (FR-V4). Everyone who sees the vehicle sees who has it now; the history, and choosing a driver to
// assign, need driver:read.
const props = defineProps<{ vehicle: ApiSchema<'VehicleResponse'> }>()
// `changed`: the vehicle's current drivers may not be as the page has them; it reads the vehicle again.
const emit = defineEmits<{ changed: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
const canReadDrivers = computed(() => auth.hasPermission('driver:read'))
const canAssign = computed(
  () =>
    canReadDrivers.value &&
    auth.hasPermission('vehicle:assign') &&
    props.vehicle.operationalStatus !== 'archived',
)
const { data, loading, failed, reload } = useLoad(() => listVehicleAssignments(props.vehicle.id))

// Read again for another vehicle, and when its current drivers change: archiving the vehicle ends their assignments.
watch(
  () => [props.vehicle.id, ...props.vehicle.assignedDrivers.map((d) => d.id)].join(),
  () => {
    if (canReadDrivers.value) void reload()
  },
  { immediate: true },
)

const assigning = ref(false)
const ending = ref<VehicleAssignment | null>(null)
function changed() {
  void reload()
  emit('changed')
}
</script>

<template>
  <NCard :title="t('drivers.vehicleCard.title')" size="small" data-test="vehicle-drivers">
    <template v-if="canAssign" #header-extra>
      <NButton size="small" data-test="assign-driver" @click="assigning = true">{{
        t('drivers.assignments.assignDriver')
      }}</NButton>
    </template>
    <PageState
      v-if="canReadDrivers"
      :loading="loading"
      :failed="failed"
      :empty="false"
      :empty-title="''"
      @retry="reload"
    >
      <AssignmentList
        v-if="data?.length"
        :assignments="data"
        names="driver"
        @end="(a) => (ending = a)"
      />
      <p v-else-if="data" class="none" data-test="no-drivers">
        {{ t('drivers.vehicleCard.none') }}
      </p>
    </PageState>
    <p v-else-if="vehicle.assignedDrivers.length === 0" class="none" data-test="no-drivers">
      {{ t('drivers.vehicleCard.none') }}
    </p>
    <p v-else class="names" data-test="current-drivers">
      {{ vehicle.assignedDrivers.map((d) => d.name).join(', ') }}
    </p>
    <AssignDrawer
      v-model:show="assigning"
      :vehicle-id="vehicle.id"
      @saved="changed"
      @stale="changed"
    />
    <EndAssignmentDialog v-model:assignment="ending" @saved="changed" @stale="changed" />
  </NCard>
</template>

<style scoped>
.none,
.names {
  margin: 0;
}

.none {
  color: var(--fc-text-secondary);
}

.names {
  overflow-wrap: anywhere;
}
</style>
