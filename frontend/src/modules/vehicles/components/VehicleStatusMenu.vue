<script setup lang="ts">
import { ChevronDown } from 'lucide-vue-next'
import { NButton, NDropdown, NIcon, useMessage } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import { fieldErrors, problemCode } from '@/shared/api/errors'

import { changeVehicleStatus } from '../api/vehicles'
import { useVehicleWrite } from '../composables/useVehicleWrite'
import { writeErrorMessage } from '../forms'
import { operationalStatuses, type Vehicle } from '../types'

// Changes the operational status (FR-V9; specs/vehicles.md, Demo v1, part 2). In service is disabled
// while the vehicle is not road legal (FR-V7), and the reason is shown; the API refuses it too.
const props = defineProps<{ vehicle: Vehicle }>()
// `stale`: the vehicle changed since it was read (409 row-changed); the page reads it again.
const emit = defineEmits<{ saved: [vehicle: Vehicle]; stale: [] }>()

const { t } = useI18n()
const message = useMessage()
const { saving, run } = useVehicleWrite(changeVehicleStatus)

const options = computed(() =>
  operationalStatuses
    .filter((status) => status !== props.vehicle.operationalStatus)
    .map((status) => ({
      key: status,
      label: t(`vehicles.write.statusTo.${status}`),
      disabled: status === 'in_service' && props.vehicle.notRoadLegal,
    })),
)

async function choose(status: string) {
  try {
    emit(
      'saved',
      await run(props.vehicle.id, {
        operationalStatus: status,
        rowVersion: props.vehicle.rowVersion,
      }),
    )
  } catch (e) {
    // A 400 is the API refusing the status itself (only the status and version are sent): its text says why.
    const refused = Object.values(fieldErrors(e))[0]
    message.error(refused ?? writeErrorMessage(e, () => false, t) ?? t('vehicles.write.failed'))
    if (problemCode(e) === 'row-changed') emit('stale')
  }
}
</script>

<template>
  <span class="status-menu">
    <NDropdown trigger="click" :options="options" @select="choose">
      <NButton :loading="saving" :disabled="saving" icon-placement="right" data-test="status-menu">
        {{ t('vehicles.write.changeStatus') }}
        <template #icon>
          <NIcon aria-hidden="true"><ChevronDown /></NIcon>
        </template>
      </NButton>
    </NDropdown>
    <span
      v-if="vehicle.notRoadLegal && vehicle.operationalStatus !== 'in_service'"
      class="hint"
      data-test="status-hint"
    >
      {{ t('vehicles.write.inServiceBlocked') }}
    </span>
  </span>
</template>

<style scoped>
.status-menu {
  display: inline-flex;
  flex-direction: column;
  gap: 4px;
}

.hint {
  max-width: 260px;
  font-size: 12px;
  color: var(--fc-text-secondary);
}
</style>
