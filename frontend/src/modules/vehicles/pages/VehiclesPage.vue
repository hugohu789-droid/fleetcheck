<script setup lang="ts">
import { refDebounced } from '@vueuse/core'
import { Plus, Truck } from 'lucide-vue-next'
import { NButton, NCheckbox, NIcon, NInput, NSelect, useMessage } from 'naive-ui'
import { computed, h, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRouter } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { PhotoThumb, PhotoViewer, type StoredFile } from '@/modules/files'
import DataTable, { type DataColumn } from '@/shared/components/DataTable.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'

import { getVehicle } from '../api/vehicles'
import VehicleFormDrawer from '../components/VehicleFormDrawer.vue'
import { useVehicles } from '../composables/useVehicles'
import { formatDue, formatKm } from '../format'
import { complianceStatusType, operationalStatusType } from '../status'
import {
  complianceStatuses,
  operationalStatuses,
  type Vehicle,
  type VehicleSummary,
} from '../types'

const { t } = useI18n()
const router = useRouter()
const auth = useAuthStore()
const table = useVehicles()

// "Add vehicle" (specs/vehicles.md, Demo v1, part 2): once added, the vehicle's own page opens.
const adding = ref(false)
const message = useMessage()
function added(vehicle: Vehicle, photosNotAdded: string[]) {
  if (photosNotAdded.length > 0)
    message.warning(t('files.notAdded', { names: photosNotAdded.join(', ') }), {
      duration: 0, // Until it is read: the vehicle's page does not say it again.
      closable: true,
    })
  void router.push({ name: 'vehicle', params: { vehicleId: vehicle.id } })
}

// The list has each vehicle's main photo only; opened large, the others are read with the vehicle.
const viewing = ref<{ name: string; photos: StoredFile[] }>({ name: '', photos: [] })
const viewingIndex = ref<number | null>(null)
let latestOpened = 0
async function openPhotos(v: VehicleSummary) {
  const request = ++latestOpened
  try {
    const { photos } = await getVehicle(v.id)
    if (request !== latestOpened) return
    viewing.value = { name: v.plate, photos }
    viewingIndex.value = photos.length > 0 ? 0 : null
  } catch {
    if (request === latestOpened) message.error(t('files.cannotOpen'))
  }
}

// The search box updates the URL once typing pauses, so each key press does not send a request.
const search = ref(table.query.value.filters.search ?? '')
const debouncedSearch = refDebounced(search, 300)
watch(debouncedSearch, (value) => void table.setFilter('search', value.trim() || undefined))
watch(
  () => table.query.value.filters.search,
  (value) => {
    if ((value ?? '') !== search.value.trim()) search.value = value ?? ''
  },
)

const operationalOptions = computed(() =>
  operationalStatuses.map((value) => ({
    value,
    label: t(`vehicles.operationalStatuses.${value}`),
  })),
)
const complianceOptions = computed(() =>
  complianceStatuses.map((value) => ({ value, label: t(`vehicles.complianceStatuses.${value}`) })),
)

// The compliance tag, and beside it the red not-road-legal tag when the server says so (FR-V7).
function complianceCell(v: VehicleSummary) {
  const tags = [
    h(StatusTag, {
      label: t(`vehicles.complianceStatuses.${v.complianceStatus}`),
      type: complianceStatusType[v.complianceStatus] ?? 'default',
    }),
  ]
  if (v.notRoadLegal) {
    tags.push(h(StatusTag, { label: t('vehicles.notRoadLegal'), type: 'error' }))
  }
  return h('span', { class: 'tags' }, tags)
}

// The plate opens the vehicle: a link, so the keyboard and a new tab both work. To its left the vehicle's small photo,
// where photos can be kept (specs/vehicles.md, "Vehicle photos").
function plateCell(v: VehicleSummary) {
  const link = h(
    RouterLink,
    {
      to: { name: 'vehicle', params: { vehicleId: v.id } },
      class: 'mono plate-link',
      'data-test': 'vehicle-link',
    },
    () => v.plate,
  )
  if (!auth.filesEnabled) return link
  return h('span', { class: 'plate-cell' }, [
    h('span', { class: 'plate-photo' }, [
      h(PhotoThumb, {
        fileId: v.mainPhotoId,
        label: t('files.title', { name: v.plate }),
        onOpen: () => void openPhotos(v),
      }),
    ]),
    link,
  ])
}

const columns = computed<DataColumn<VehicleSummary>[]>(() => [
  {
    key: 'plate',
    title: t('vehicles.columns.plate'),
    sortField: 'plate',
    render: plateCell,
  },
  {
    key: 'vehicle',
    title: t('vehicles.columns.vehicle'),
    render: (v) => t('vehicles.makeModelYear', { make: v.make, model: v.model, year: v.year }),
  },
  {
    key: 'jurisdiction',
    title: t('vehicles.columns.jurisdiction'),
    render: (v) => v.jurisdictionCode,
  },
  {
    key: 'operationalStatus',
    title: t('vehicles.columns.operationalStatus'),
    render: (v) =>
      h(StatusTag, {
        label: t(`vehicles.operationalStatuses.${v.operationalStatus}`),
        type: operationalStatusType[v.operationalStatus] ?? 'default',
      }),
  },
  {
    key: 'complianceStatus',
    title: t('vehicles.columns.complianceStatus'),
    sortField: 'complianceStatus',
    render: complianceCell,
  },
  {
    key: 'nextDue',
    title: t('vehicles.columns.nextDue'),
    sortField: 'nextDueDate',
    render: (v) =>
      h('div', { class: 'num' }, [
        v.nextDue
          ? t('vehicles.nextDueAt', {
              name: v.nextDue.obligationName,
              when: formatDue(t, v.nextDue),
            })
          : v.nextDueDistance
            ? null
            : t('vehicles.nextDueNone'),
        // Beside the date: which of the two comes first is not known (FR-C3a).
        v.nextDueDistance
          ? h('div', { 'data-test': 'next-due-distance' }, distanceLeft(v.nextDueDistance))
          : null,
      ]),
  },
])

function distanceLeft(due: NonNullable<VehicleSummary['nextDueDistance']>) {
  const km = due.kmLeft === null ? null : Number(due.kmLeft)
  const when =
    km === null
      ? formatKm(t, due.dueOdometerKm)
      : t(km > 0 ? 'vehicles.kmLeft' : 'vehicles.kmPast', { km: formatKm(t, Math.abs(km)) })
  return t('vehicles.nextDueAt', { name: due.obligationName, when })
}
</script>

<template>
  <section>
    <PageHeader :title="t('vehicles.title')" :subtitle="t('vehicles.subtitle')">
      <template #actions>
        <NButton
          v-permission="'vehicle:write'"
          type="primary"
          data-test="add-vehicle"
          @click="adding = true"
        >
          <template #icon>
            <NIcon aria-hidden="true"><Plus /></NIcon>
          </template>
          {{ t('vehicles.write.addVehicle') }}
        </NButton>
      </template>
    </PageHeader>
    <VehicleFormDrawer v-model:show="adding" @saved="added" />
    <PhotoViewer v-model:index="viewingIndex" :photos="viewing.photos" :name="viewing.name" />

    <div class="filters">
      <NInput
        v-model:value="search"
        clearable
        :placeholder="t('vehicles.searchPlaceholder')"
        :input-props="{ 'aria-label': t('common.search') }"
        class="search"
        data-test="vehicle-search"
      />
      <NSelect
        :value="table.query.value.filters.operationalStatus ?? null"
        :options="operationalOptions"
        clearable
        :placeholder="t('vehicles.operationalFilter')"
        :input-props="{ 'aria-label': t('vehicles.operationalFilter') }"
        class="select"
        data-test="vehicle-operational-status"
        @update:value="(v: string | null) => table.setFilter('operationalStatus', v ?? undefined)"
      />
      <NSelect
        :value="table.query.value.filters.complianceStatus ?? null"
        :options="complianceOptions"
        clearable
        :placeholder="t('vehicles.complianceFilter')"
        :input-props="{ 'aria-label': t('vehicles.complianceFilter') }"
        class="select"
        data-test="vehicle-compliance-status"
        @update:value="(v: string | null) => table.setFilter('complianceStatus', v ?? undefined)"
      />
      <NCheckbox
        :checked="table.query.value.filters.notRoadLegal === 'true'"
        data-test="vehicle-not-road-legal"
        @update:checked="(on: boolean) => table.setFilter('notRoadLegal', on ? 'true' : undefined)"
      >
        {{ t('vehicles.notRoadLegalOnly') }}
      </NCheckbox>
      <!-- For a user linked to a driver (FR-V4); also while the URL has it, so it can be turned off. -->
      <NCheckbox
        v-if="auth.user?.driver || table.query.value.filters.assignedToMe"
        :checked="table.query.value.filters.assignedToMe === 'true'"
        data-test="vehicle-assigned-to-me"
        @update:checked="(on: boolean) => table.setFilter('assignedToMe', on ? 'true' : undefined)"
      >
        {{ t('vehicles.assignedToMe') }}
      </NCheckbox>
    </div>

    <PageState
      :loading="table.loading.value"
      :failed="table.failed.value"
      :empty="table.total.value === 0"
      :empty-title="t('vehicles.empty')"
      :empty-description="t('vehicles.emptyHint')"
      :empty-icon="Truck"
      @retry="table.reload"
    >
      <DataTable
        :columns="columns"
        :rows="table.rows.value"
        :row-key="(v: VehicleSummary) => v.id"
        :total="table.total.value"
        :page="table.query.value.page"
        :page-size="table.query.value.pageSize"
        :sort="table.query.value.sort"
        @update:page="table.setPage"
        @update:page-size="table.setPageSize"
        @update:sort="table.setSort"
      />
    </PageState>
  </section>
</template>

<style scoped>
.filters {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  align-items: center;
  margin-bottom: 16px;
}

.search {
  flex: 1 1 240px;
  max-width: 360px;
}

.select {
  flex: 0 1 200px;
  min-width: 160px;
}

/* The cells are drawn by the table (render functions), so these reach them with :deep. */
/* The theme's colour, not the browser's default link blue, which is hard to read in dark mode. */
:deep(.plate-link) {
  color: var(--fc-primary);
}

:deep(.plate-cell) {
  display: inline-flex;
  gap: 12px;
  align-items: center;
  vertical-align: middle;
}

:deep(.plate-photo) {
  flex-shrink: 0;
  width: 64px;
}

:deep(.mono) {
  font-family: var(--fc-font-mono);
}

:deep(.mono),
:deep(.num) {
  white-space: nowrap;
}

:deep(.tags) {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 4px;
}
</style>
