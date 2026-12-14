<script setup lang="ts">
import { refDebounced } from '@vueuse/core'
import { IdCard, Plus } from 'lucide-vue-next'
import { NButton, NIcon, NInput, NSelect } from 'naive-ui'
import { computed, h, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import DataTable, { type DataColumn } from '@/shared/components/DataTable.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'

import DriverFormDrawer from '../components/DriverFormDrawer.vue'
import LicenceDate from '../components/LicenceDate.vue'
import { useDrivers } from '../composables/useDrivers'
import { licenceStatuses } from '../licence'
import { driverStatuses, type Driver } from '../types'

// The organisation's drivers (FR-V4). A name opens the driver's page, where they are edited and assigned.
const { t } = useI18n()
const table = useDrivers()
const adding = ref(false)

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

const statusOptions = computed(() =>
  driverStatuses.map((value) => ({ value, label: t(`drivers.statuses.${value}`) })),
)

// The API gives the licences only to who may see them; once one came, the column and the filter stay for the visit, also
// while a search finds nobody.
const seesLicences = ref(table.query.value.filters.licenceStatus !== undefined)
watch(
  table.rows,
  (rows) => {
    if (rows.some((d) => d.licence)) seesLicences.value = true
  },
  { immediate: true },
)
const licenceOptions = computed(() =>
  licenceStatuses.map((value) => ({ value, label: t(`drivers.licence.filters.${value}`) })),
)

const columns = computed<DataColumn<Driver>[]>(() => [
  {
    key: 'name',
    title: t('drivers.columns.name'),
    sortField: 'name',
    render: (d) =>
      h(
        RouterLink,
        {
          to: { name: 'driver', params: { driverId: d.id } },
          class: 'name-link',
          'data-test': 'driver-link',
        },
        () => d.name,
      ),
  },
  {
    key: 'vehicles',
    title: t('drivers.columns.vehicles'),
    render: (d) => String(d.currentVehicleCount),
  },
  {
    key: 'user',
    title: t('drivers.columns.user'),
    render: (d) => d.user?.displayName ?? t('drivers.noUser'),
  },
  ...(seesLicences.value
    ? [
        {
          key: 'licence',
          title: t('drivers.columns.licence'),
          sortField: 'licenceExpiresOn',
          render: (d: Driver) => (d.licence ? h(LicenceDate, { licence: d.licence }) : ''),
        },
      ]
    : []),
])
</script>

<template>
  <section>
    <PageHeader :title="t('drivers.title')" :subtitle="t('drivers.subtitle')">
      <template #actions>
        <NButton
          v-permission="'driver:write'"
          type="primary"
          data-test="add-driver"
          @click="adding = true"
        >
          <template #icon>
            <NIcon aria-hidden="true"><Plus /></NIcon>
          </template>
          {{ t('drivers.form.add') }}
        </NButton>
      </template>
    </PageHeader>
    <DriverFormDrawer v-model:show="adding" @saved="table.reload" />

    <div class="filters">
      <NInput
        v-model:value="search"
        clearable
        :placeholder="t('drivers.searchPlaceholder')"
        :input-props="{ 'aria-label': t('common.search') }"
        class="search"
        data-test="driver-search"
      />
      <NSelect
        :value="table.query.value.filters.status ?? 'active'"
        :options="statusOptions"
        :input-props="{ 'aria-label': t('drivers.statusFilter') }"
        class="select"
        data-test="driver-status"
        @update:value="(v: string) => table.setFilter('status', v === 'active' ? undefined : v)"
      />
      <NSelect
        v-if="seesLicences"
        :value="table.query.value.filters.licenceStatus ?? null"
        :options="licenceOptions"
        clearable
        :placeholder="t('drivers.licence.filter')"
        :input-props="{ 'aria-label': t('drivers.licence.filter') }"
        class="select"
        data-test="driver-licence-filter"
        @update:value="(v: string | null) => table.setFilter('licenceStatus', v ?? undefined)"
      />
    </div>

    <PageState
      :loading="table.loading.value"
      :failed="table.failed.value"
      :empty="table.total.value === 0"
      :empty-title="t('drivers.empty')"
      :empty-description="t('drivers.emptyHint')"
      :empty-icon="IdCard"
      @retry="table.reload"
    >
      <DataTable
        :columns="columns"
        :rows="table.rows.value"
        :row-key="(d: Driver) => d.id"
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
  margin-bottom: 16px;
}

.search {
  flex: 1 1 240px;
  max-width: 360px;
}

.select {
  flex: 0 1 180px;
}

/* The cells are drawn by the table (render functions), so this reaches them with :deep. */
:deep(.name-link) {
  color: var(--fc-primary);
}
</style>
