<script setup lang="ts">
import { NAlert, NButton, NCard } from 'naive-ui'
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
import ReturnVehicleDialog from './ReturnVehicleDialog.vue'

// A vehicle's drivers (FR-V4). Everyone who sees the vehicle sees who has it now; the history, and choosing a driver to
// assign, need driver:read. Whoever has the vehicle can return it.
const props = defineProps<{ vehicle: ApiSchema<'VehicleResponse'> }>()
// `changed`: the vehicle's current drivers may not be as the page has them; it reads the vehicle again.
// `returned`: the user no longer has it, and may no longer see it.
const emit = defineEmits<{ changed: []; returned: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
const canReadDrivers = computed(() => auth.hasPermission('driver:read'))
const canAssign = computed(
  () =>
    canReadDrivers.value &&
    auth.hasPermission('vehicle:assign') &&
    props.vehicle.operationalStatus !== 'archived',
)
const canReturn = computed(
  () => props.vehicle.myAssignmentId !== null && auth.hasPermission('vehicle:return'),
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

// Said by the API only to who may see the licence; the driver keeps the vehicle until they return it.
const expired = computed(() => props.vehicle.assignedDrivers.filter((d) => d.licenceExpired))

const assigning = ref(false)
const returning = ref(false)
const ending = ref<VehicleAssignment | null>(null)
function changed() {
  if (canReadDrivers.value) void reload()
  emit('changed')
}
</script>

<template>
  <NCard :title="t('drivers.vehicleCard.title')" size="small" data-test="vehicle-drivers">
    <template v-if="canAssign || canReturn" #header-extra>
      <span class="buttons">
        <NButton
          v-if="canReturn"
          size="small"
          data-test="return-vehicle"
          @click="returning = true"
          >{{ t('drivers.assignments.return') }}</NButton
        >
        <NButton
          v-if="canAssign"
          size="small"
          data-test="assign-driver"
          @click="assigning = true"
          >{{ t('drivers.assignments.assignDriver') }}</NButton
        >
      </span>
    </template>
    <NAlert
      v-for="d in expired"
      :key="d.id"
      type="error"
      class="expired"
      data-test="licence-expired"
      >{{ t('drivers.licence.mustNotDrive', { name: d.name }) }}</NAlert
    >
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
    <ReturnVehicleDialog
      v-model:show="returning"
      :vehicle="vehicle"
      @returned="emit('returned')"
      @stale="changed"
    />
    <EndAssignmentDialog v-model:assignment="ending" @saved="changed" @stale="changed" />
  </NCard>
</template>

<style scoped>
.expired {
  margin-bottom: 12px;
}

.buttons {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 8px;
  justify-content: flex-end;
}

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
