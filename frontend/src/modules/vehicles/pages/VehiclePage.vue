<script setup lang="ts">
import { ArrowLeft, Truck } from 'lucide-vue-next'
import { NButton, NIcon } from 'naive-ui'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute, useRouter } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { VehicleDriversCard } from '@/modules/drivers'
import { FilesDrawer, withFiles, type FilesOwner, type StoredFile } from '@/modules/files'
import { VehicleLogCard } from '@/modules/logEntries'
import EmptyState from '@/shared/components/EmptyState.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate } from '@/shared/utils/dates'

import DueItemsCard from '../components/DueItemsCard.vue'
import ReadingFormDrawer from '../components/ReadingFormDrawer.vue'
import RecordCostDrawer from '../components/RecordCostDrawer.vue'
import RecordFormDrawer from '../components/RecordFormDrawer.vue'
import VehicleDetailsCard from '../components/VehicleDetailsCard.vue'
import VehicleFormDrawer from '../components/VehicleFormDrawer.vue'
import VehicleHistoryCards from '../components/VehicleHistoryCards.vue'
import VehicleStatusMenu from '../components/VehicleStatusMenu.vue'
import { useVehicle } from '../composables/useVehicle'
import { complianceStatusType, operationalStatusType } from '../status'
import type { ComplianceRecord, Vehicle } from '../types'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const vehicleId = computed(() => String(route.params.vehicleId))
const { vehicle, loading, failed, notFound, reload } = useVehicle(vehicleId)

// The API's rules (specs/vehicles.md, "Drivers and assignments"): without vehicle:write, records and readings go only
// on a vehicle assigned to the driver linked to the user.
const auth = useAuthStore()
const canEdit = computed(() => auth.hasPermission('vehicle:write'))
const canAddRecords = computed(
  () =>
    auth.hasPermission('vehicle_record:write') &&
    (canEdit.value || vehicle.value?.assignedToMe === true),
)
// The card shows the entries of the types the user may read ("Vehicle log", task 2).
const canReadLog = computed(
  () => auth.hasPermission('cost:read') || auth.hasPermission('maintenance:read'),
)

// The writes of specs/vehicles.md, Demo v1, part 2: each answers the vehicle as it is now, which the
// page shows at once (a new record or reading at the top of its history).
const editing = ref(false)
const addingRecord = ref(false)
// The record a due item asks for; null when the form was opened from the top of the page.
const recordWanted = ref<string | null>(null)
function addRecord(obligationCode: string | null) {
  recordWanted.value = obligationCode
  addingRecord.value = true
}
const addingReading = ref(false)
const addingCostTo = ref<ComplianceRecord | null>(null)
// A cost added to a record is a new log entry: the Log card starts again with it.
const logVersion = ref(0)
function costSaved(changed: Vehicle) {
  saved(changed)
  logVersion.value++
}
// Someone else added it meanwhile: the record and the log both show something older.
function costStale() {
  logVersion.value++
  void reload()
}
const filesOf = ref<FilesOwner | null>(null)
function openFiles(record: ComplianceRecord) {
  filesOf.value = {
    kind: 'record',
    id: record.id,
    name: t('vehicles.detail.record.filesOf', {
      record: t(`vehicles.obligations.${record.obligationCode}`),
      date: formatDate(record.issuedOn),
    }),
    files: record.files,
    canChange: canAddRecords.value,
  }
}
function openPhotos(of: Vehicle) {
  filesOf.value = {
    kind: 'vehicle',
    id: of.id,
    name: of.plate,
    files: of.photos,
    canChange: canEdit.value,
    noNew: of.operationalStatus === 'archived',
  }
}
function filesChanged(id: string, files: StoredFile[]) {
  if (vehicle.value?.id === id) vehicle.value = { ...vehicle.value, photos: files }
  else if (vehicle.value)
    vehicle.value = { ...vehicle.value, records: withFiles(vehicle.value.records, id, files) }
}
function saved(changed: Vehicle) {
  vehicle.value = changed
}

// After returning it a driver no longer sees the vehicle, so everyone goes back to the list.
function returned() {
  void router.push({ name: 'vehicles' })
}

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
        <span v-if="canEdit || canAddRecords" class="buttons" data-test="vehicle-actions">
          <NButton v-if="canEdit" data-test="edit-vehicle" @click="editing = true">{{
            t('vehicles.write.edit')
          }}</NButton>
          <template v-if="canAddRecords">
            <NButton data-test="add-record" @click="addRecord(null)">{{
              t('vehicles.write.addRecord')
            }}</NButton>
            <NButton data-test="add-reading" @click="addingReading = true">{{
              t('vehicles.write.addReading')
            }}</NButton>
          </template>
          <VehicleStatusMenu v-if="canEdit" :vehicle="vehicle" @saved="saved" @stale="reload" />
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
        <DueItemsCard
          :vehicle="vehicle"
          :can-add-records="canAddRecords"
          @add-record="addRecord"
          @add-reading="addingReading = true"
        />
        <VehicleDetailsCard
          :vehicle="vehicle"
          :can-edit="canEdit"
          @change-photos="openPhotos(vehicle)"
        />
        <VehicleDriversCard :vehicle="vehicle" @changed="reload" @returned="returned" />
        <VehicleLogCard v-if="canReadLog" :key="logVersion" :vehicle="vehicle" @changed="reload" />
        <VehicleHistoryCards
          :vehicle="vehicle"
          :can-add-records="canAddRecords"
          @add-cost="(record) => (addingCostTo = record)"
          @files="openFiles"
        />
      </div>
    </PageState>

    <template v-if="vehicle">
      <VehicleFormDrawer v-model:show="editing" :vehicle="vehicle" @saved="saved" @stale="reload" />
      <RecordFormDrawer
        v-model:show="addingRecord"
        :vehicle="vehicle"
        :obligation-code="recordWanted"
        @saved="saved"
      />
      <RecordCostDrawer
        v-model:record="addingCostTo"
        :vehicle="vehicle"
        @saved="costSaved"
        @stale="costStale"
      />
      <FilesDrawer v-model:owner="filesOf" @changed="filesChanged" @stale="reload" />
      <ReadingFormDrawer v-model:show="addingReading" :vehicle="vehicle" @saved="saved" />
    </template>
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

.buttons {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 8px;
  align-items: flex-start;
}

.sections {
  display: grid;
  gap: 16px;
}
</style>
