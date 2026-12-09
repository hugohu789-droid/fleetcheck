<script setup lang="ts" generic="Row extends RowData">
import { breakpointsTailwind, useBreakpoints } from '@vueuse/core'
import { type DataTableColumns, type DataTableSortState, NDataTable, NPagination } from 'naive-ui'
import type { RowData } from 'naive-ui/es/data-table/src/interface'
import { computed, type VNodeChild } from 'vue'

import { pageSizes } from '../composables/useTable'

/** One column: its title, its cell, and the API sort field when the list can sort by it. */
export interface DataColumn<Row> {
  key: string
  title: string
  render: (row: Row) => VNodeChild
  /** The `sort` field (SPEC 7.2) this column sorts by; without one the column does not sort. */
  sortField?: string
}

/**
 * A server-paged list (docs/frontend.md, Pages): a table from 768 px, and cards below, where the first
 * column is the card's title (design-system 4.2). Paging and sort are the page's `useTable` state.
 */
const props = defineProps<{
  columns: DataColumn<Row>[]
  rows: Row[]
  rowKey: (row: Row) => string
  total: number
  page: number
  pageSize: number
  /** `field` or `-field`. */
  sort: string
  loading?: boolean
}>()
const emit = defineEmits<{
  'update:page': [page: number]
  'update:pageSize': [pageSize: number]
  'update:sort': [sort: string]
}>()

const wide = useBreakpoints(breakpointsTailwind).greaterOrEqual('md')

const sortField = computed(() => props.sort.replace(/^-/, ''))
const descending = computed(() => props.sort.startsWith('-'))

const tableColumns = computed<DataTableColumns<Row>>(() =>
  props.columns.map((column) => ({
    key: column.key,
    title: column.title,
    render: column.render,
    sorter: column.sortField ? true : undefined,
    sortOrder:
      column.sortField === undefined
        ? undefined
        : column.sortField === sortField.value
          ? descending.value
            ? 'descend'
            : 'ascend'
          : false,
  })),
)

// The direction is decided here, not by Naive UI (which starts at descending and has an unsorted step):
// a new column sorts ascending, and the sorted column flips. The list is always sorted by something.
function onSorter(state: DataTableSortState | DataTableSortState[] | null) {
  const sorter = Array.isArray(state) ? state[0] : state
  const field = props.columns.find((c) => c.key === sorter?.columnKey)?.sortField
  if (!field) {
    return
  }
  const flip = field === sortField.value && !descending.value
  emit('update:sort', (flip ? '-' : '') + field)
}

const pagination = computed(() => ({
  page: props.page,
  pageSize: props.pageSize,
  itemCount: props.total,
  pageSizes,
  showSizePicker: true,
  onUpdatePage: (page: number) => emit('update:page', page),
  onUpdatePageSize: (pageSize: number) => emit('update:pageSize', pageSize),
}))

const [titleColumn, ...detailColumns] = props.columns
</script>

<template>
  <NDataTable
    v-if="wide"
    remote
    :columns="tableColumns"
    :data="rows"
    :row-key="rowKey"
    :loading="loading"
    :pagination="pagination"
    data-test="data-table"
    @update:sorter="onSorter"
  />
  <div v-else class="cards" data-test="data-cards">
    <article v-for="row in rows" :key="rowKey(row)" class="card" data-test="data-card">
      <div class="card-title"><component :is="() => titleColumn?.render(row)" /></div>
      <dl>
        <div v-for="column in detailColumns" :key="column.key" class="field">
          <dt>{{ column.title }}</dt>
          <dd><component :is="() => column.render(row)" /></dd>
        </div>
      </dl>
    </article>
    <NPagination
      :page="page"
      :page-size="pageSize"
      :item-count="total"
      simple
      class="card-pagination"
      @update:page="(p: number) => emit('update:page', p)"
    />
  </div>
</template>

<style scoped>
/* A header stays on one line, so a narrow column does not break a word in two. */
:deep(.n-data-table-th) {
  white-space: nowrap;
}

.cards {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.card {
  padding: 12px 16px;
  background: var(--fc-surface);
  border: 1px solid var(--fc-border);
  border-radius: 8px;
}

.card-title {
  margin: 0 0 8px;
  font-size: 15px;
  font-weight: 600;
}

dl {
  display: grid;
  gap: 6px;
  margin: 0;
}

.field {
  display: flex;
  justify-content: space-between;
  gap: 12px;
}

dt {
  color: var(--fc-text-secondary);
}

dd {
  margin: 0;
  text-align: right;
}

.card-pagination {
  justify-content: center;
}
</style>
