<script setup lang="ts">
import { Receipt, Wrench } from 'lucide-vue-next'
import { computed, h, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import DataTable, { type DataColumn } from '@/shared/components/DataTable.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import { formatDate } from '@/shared/utils/dates'

import { useLogEntries } from '../composables/useLogEntries'
import { formatMoney } from '../format'
import type { LogEntry, Menu } from '../types'

import LogEntryActions from './LogEntryActions.vue'
import LogEntryFilters from './LogEntryFilters.vue'
import LogEntryFormDrawer from './LogEntryFormDrawer.vue'
import LogEntrySummary from './LogEntrySummary.vue'
import RemoveEntryDialog from './RemoveEntryDialog.vue'

// The Costs and the Maintenance page: the entries of every vehicle the user sees, and what all that match cost. A new
// entry is added on its vehicle's page.
const props = defineProps<{ menu: Menu }>()
const { t } = useI18n()
const table = useLogEntries(props.menu)

const editing = ref<LogEntry | null>(null)
const formOpen = ref(false)
const removing = ref<LogEntry | null>(null)
function edit(entry: LogEntry) {
  editing.value = entry
  formOpen.value = true
}

const columns = computed<DataColumn<LogEntry>[]>(() => [
  {
    key: 'entry',
    title: t('logEntries.columns.entry'),
    render: (e) => h(LogEntrySummary, { entry: e }),
  },
  {
    key: 'date',
    title: t('logEntries.columns.date'),
    sortField: 'date',
    render: (e) => h('span', { class: 'num' }, formatDate(e.date)),
  },
  {
    key: 'vehicle',
    title: t('logEntries.columns.vehicle'),
    render: (e) =>
      h(
        RouterLink,
        { to: { name: 'vehicle', params: { vehicleId: e.vehicle.id } }, class: 'plate' },
        () => e.vehicle.plate,
      ),
  },
  {
    key: 'amount',
    title: t('logEntries.columns.amount'),
    sortField: 'amount',
    render: (e) =>
      h('span', { class: 'num' }, e.amount === null ? '–' : formatMoney(e.amount, e.currency)),
  },
  { key: 'supplier', title: t('logEntries.columns.supplier'), render: (e) => e.supplier ?? '–' },
  {
    key: 'paidBy',
    title: t('logEntries.columns.paidBy'),
    render: (e) => t(`logEntries.paymentMethods.${e.paymentMethod}`),
  },
  {
    key: 'addedBy',
    title: t('logEntries.columns.addedBy'),
    render: (e) => e.addedBy?.displayName ?? t('app.system'),
  },
  {
    key: 'actions',
    title: t('logEntries.columns.actions'),
    render: (e) =>
      e.canChange
        ? h(LogEntryActions, { entry: e, onEdit: edit, onRemove: (r) => (removing.value = r) })
        : '–',
  },
])
</script>

<template>
  <section>
    <PageHeader :title="t(`menu.${menu}`)" :subtitle="t(`logEntries.subtitles.${menu}`)" />
    <LogEntryFilters :menu="menu" :filters="table.query.value.filters" @change="table.setFilter" />
    <PageState
      :loading="table.loading.value"
      :failed="table.failed.value"
      :empty="table.total.value === 0"
      :empty-title="t('logEntries.empty')"
      :empty-description="t('logEntries.emptyHint')"
      :empty-icon="menu === 'costs' ? Receipt : Wrench"
      @retry="table.reload"
    >
      <p class="total" data-test="log-total">
        {{
          t('logEntries.total', {
            amount: formatMoney(table.totalAmount.value, table.currency.value),
          })
        }}
      </p>
      <DataTable
        :columns="columns"
        :rows="table.rows.value"
        :row-key="(e: LogEntry) => e.id"
        :total="table.total.value"
        :page="table.query.value.page"
        :page-size="table.query.value.pageSize"
        :sort="table.query.value.sort"
        @update:page="table.setPage"
        @update:page-size="table.setPageSize"
        @update:sort="table.setSort"
      />
    </PageState>
    <LogEntryFormDrawer
      v-model:show="formOpen"
      :vehicle-id="editing?.vehicle.id ?? ''"
      :plate="editing?.vehicle.plate ?? ''"
      :entry="editing"
      @saved="table.reload"
      @stale="table.reload"
    />
    <RemoveEntryDialog v-model:entry="removing" @saved="table.reload" @stale="table.reload" />
  </section>
</template>

<style scoped>
.total {
  margin: 0 0 12px;
  font-weight: 600;
}

/* Drawn by the table (render functions), so reached with :deep. */
:deep(.num),
:deep(.plate) {
  white-space: nowrap;
}

:deep(.plate) {
  font-family: var(--fc-font-mono);
  color: var(--fc-primary);
}
</style>
