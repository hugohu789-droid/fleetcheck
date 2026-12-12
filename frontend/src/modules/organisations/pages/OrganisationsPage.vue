<script setup lang="ts">
import { refDebounced } from '@vueuse/core'
import { Building2, Plus } from 'lucide-vue-next'
import { NButton, NIcon, NInput, NSelect } from 'naive-ui'
import { computed, h, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import DataTable, { type DataColumn } from '@/shared/components/DataTable.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate } from '@/shared/utils/dates'

import OrganisationFormDrawer from '../components/OrganisationFormDrawer.vue'
import TemporaryPasswordDialog from '../components/TemporaryPasswordDialog.vue'
import { useOrganisations } from '../composables/useOrganisations'
import { organisationStatusType } from '../status'
import { organisationStatuses, type CreatedOrganisation, type OrganisationSummary } from '../types'

const { t } = useI18n()
const table = useOrganisations()

// A new organisation: the form, then its first admin's temporary password, shown once (FR-T5).
const adding = ref(false)
const created = ref<CreatedOrganisation | null>(null)
const showPassword = ref(false)
function onCreated(organisation: CreatedOrganisation) {
  created.value = organisation
  showPassword.value = true
  void table.reload()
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

const statusOptions = computed(() =>
  organisationStatuses.map((status) => ({
    value: status,
    label: t(`organisations.statuses.${status}`),
  })),
)

const columns = computed<DataColumn<OrganisationSummary>[]>(() => [
  {
    key: 'tradingName',
    title: t('organisations.columns.tradingName'),
    sortField: 'tradingName',
    // The name opens the organisation: a link, so the keyboard and a new tab both work.
    render: (o) =>
      h(
        RouterLink,
        {
          to: { name: 'organisation', params: { organisationId: o.id } },
          'data-test': 'organisation-link',
        },
        () => o.tradingName,
      ),
  },
  {
    key: 'code',
    title: t('organisations.columns.code'),
    sortField: 'code',
    render: (o) => h('span', { class: 'mono' }, o.code),
  },
  {
    key: 'status',
    title: t('organisations.columns.status'),
    sortField: 'status',
    render: (o) =>
      h(StatusTag, {
        label: t(`organisations.statuses.${o.status}`),
        type: organisationStatusType[o.status],
      }),
  },
  {
    key: 'jurisdiction',
    title: t('organisations.columns.jurisdiction'),
    render: (o) => o.jurisdictionCode ?? '',
  },
  {
    key: 'users',
    title: t('organisations.columns.users'),
    render: (o) =>
      h(
        'span',
        { class: 'num' },
        // No subscription yet, so usually no limit (specs/organisations-and-subscriptions.md).
        o.userLimit === null
          ? String(o.activeUserCount)
          : t('organisations.usersOfLimit', { count: o.activeUserCount, limit: o.userLimit }),
      ),
  },
  {
    key: 'subscriptionEnd',
    title: t('organisations.columns.subscriptionEnd'),
    sortField: 'subscriptionEndDate',
    render: (o) =>
      h(
        'span',
        { class: 'num' },
        // Null until subscriptions are built: no subscription to end.
        o.subscriptionEndDate
          ? formatDate(o.subscriptionEndDate)
          : t('organisations.noSubscription'),
      ),
  },
])
</script>

<template>
  <section>
    <PageHeader :title="t('organisations.title')" :subtitle="t('organisations.subtitle')">
      <template #actions>
        <NButton type="primary" data-test="add-organisation" @click="adding = true">
          <template #icon>
            <NIcon aria-hidden="true"><Plus /></NIcon>
          </template>
          {{ t('organisations.write.add') }}
        </NButton>
      </template>
    </PageHeader>
    <OrganisationFormDrawer v-model:show="adding" @created="onCreated" />
    <TemporaryPasswordDialog
      v-model:show="showPassword"
      :created="created"
      @closed="created = null"
    />

    <div class="filters">
      <NInput
        v-model:value="search"
        clearable
        :placeholder="t('organisations.searchPlaceholder')"
        :input-props="{ 'aria-label': t('common.search') }"
        class="search"
        data-test="organisation-search"
      />
      <NSelect
        :value="table.query.value.filters.status ?? null"
        :options="statusOptions"
        clearable
        :placeholder="t('organisations.statusFilter')"
        :input-props="{ 'aria-label': t('organisations.statusFilter') }"
        class="status"
        data-test="organisation-status"
        @update:value="(v: string | null) => table.setFilter('status', v ?? undefined)"
      />
    </div>

    <PageState
      :loading="table.loading.value"
      :failed="table.failed.value"
      :empty="table.total.value === 0"
      :empty-title="t('organisations.empty')"
      :empty-description="t('organisations.emptyHint')"
      :empty-icon="Building2"
      @retry="table.reload"
    >
      <DataTable
        :columns="columns"
        :rows="table.rows.value"
        :row-key="(o: OrganisationSummary) => o.id"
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

.status {
  flex: 0 1 180px;
}

/* The cells are drawn by the table (render functions), so these reach them with :deep. */
:deep(.mono) {
  font-family: var(--fc-font-mono);
}

/* Codes, counts and dates stay on one line; the trading name wraps instead. */
:deep(.mono),
:deep(.num) {
  white-space: nowrap;
}
</style>
