<script setup lang="ts">
import { ListChecks } from 'lucide-vue-next'
import { NButton, NTab, NTabs, useMessage } from 'naive-ui'
import { computed, h, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { problemCode } from '@/shared/api/errors'
import DataTable, { type DataColumn } from '@/shared/components/DataTable.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate, formatDateTime } from '@/shared/utils/dates'

import { dismissTodo, markTodoDone } from '../api/todos'
import { useTodos } from '../composables/useTodos'
import { priorityType } from '../status'
import { todoStatuses, type Todo } from '../types'

const { t } = useI18n()
const message = useMessage()
const table = useTodos()

// Done and Dismiss only for a holder of todo:write, and without vehicle:write only on their own vehicles
// (specs/roles-and-permissions.md, 3.6); the server checks both too (CLAUDE.md, Permissions).
const auth = useAuthStore()
const canClose = computed(() => auth.hasPermission('todo:write'))
// A licence's to-do is the driver's own, or anyone's who edits drivers.
const isTheirs = (todo: Todo) =>
  todo.driver
    ? todo.driver.isMe || auth.hasPermission('driver:write')
    : auth.hasPermission('vehicle:write') || todo.vehicle?.assignedToMe === true

/** The vehicle or driver a to-do is about, as a link for who may open its page. */
function about(todo: Todo) {
  if (todo.vehicle)
    return auth.hasPermission('vehicle:read')
      ? h(
          RouterLink,
          {
            to: { name: 'vehicle', params: { vehicleId: todo.vehicle.id } },
            'data-test': 'todo-vehicle',
          },
          () => todo.vehicle!.plate,
        )
      : todo.vehicle.plate
  if (todo.driver)
    return auth.hasPermission('driver:read')
      ? h(
          RouterLink,
          {
            to: { name: 'driver', params: { driverId: todo.driver.id } },
            'data-test': 'todo-driver',
          },
          () => todo.driver!.name,
        )
      : todo.driver.name
  return ''
}

// The to-do being closed, so its buttons show the wait and a second click does nothing.
const closing = ref<string | null>(null)

async function close(todo: Todo, action: 'done' | 'dismiss') {
  if (closing.value) return
  closing.value = todo.id
  try {
    await (action === 'done' ? markTodoDone(todo) : dismissTodo(todo))
    message.success(t(action === 'done' ? 'todos.markedDone' : 'todos.dismissed'))
  } catch (e) {
    // 409: closed or changed since the list was read (by someone else, or by a recalculation).
    message.error(t(problemCode(e) === 'row-changed' ? 'todos.changed' : 'todos.closeFailed'))
  } finally {
    closing.value = null
    await table.reload()
  }
}

const columns = computed<DataColumn<Todo>[]>(() => {
  const list: DataColumn<Todo>[] = [
    { key: 'title', title: t('todos.columns.title'), render: (todo) => todo.title },
    {
      key: 'vehicle',
      title: t('todos.columns.vehicle'),
      render: about,
    },
    {
      key: 'dueDate',
      title: t('todos.columns.dueDate'),
      sortField: 'dueDate',
      render: (todo) => formatDate(todo.dueDate),
    },
    {
      key: 'priority',
      title: t('todos.columns.priority'),
      sortField: 'priority',
      render: (todo) =>
        h(StatusTag, {
          label: t(`todos.priorities.${todo.priority}`),
          type: priorityType[todo.priority] ?? 'default',
        }),
    },
  ]
  if (table.status() === 'open' && canClose.value) {
    list.push({
      key: 'actions',
      title: t('todos.columns.actions'),
      render: (todo) => {
        if (!isTheirs(todo))
          return h(
            'span',
            { class: 'caption', 'data-test': 'todo-not-yours' },
            t(todo.driver ? 'todos.notYourLicence' : 'todos.notYours'),
          )
        return h('span', { class: 'actions' }, [
          h(
            NButton,
            {
              size: 'small',
              type: 'primary',
              loading: closing.value === todo.id,
              disabled: closing.value !== null,
              'data-test': 'todo-done',
              onClick: () => close(todo, 'done'),
            },
            () => t('todos.done'),
          ),
          h(
            NButton,
            {
              size: 'small',
              disabled: closing.value !== null,
              'data-test': 'todo-dismiss',
              onClick: () => close(todo, 'dismiss'),
            },
            () => t('todos.dismiss'),
          ),
        ])
      },
    })
  } else if (table.status() !== 'open') {
    list.push({
      key: 'completed',
      title: t('todos.columns.completed'),
      render: (todo) =>
        t('todos.completedBy', {
          date: todo.completedAt ? formatDateTime(todo.completedAt) : '',
          who: todo.completedBy?.displayName ?? t('todos.system'),
        }),
    })
  }
  return list
})
</script>

<template>
  <section>
    <PageHeader :title="t('todos.title')" :subtitle="t('todos.subtitle')" />

    <NTabs
      :value="table.status()"
      type="line"
      data-test="todo-tabs"
      @update:value="(v: string) => table.setFilter('status', v === 'open' ? undefined : v)"
    >
      <!-- Tabs only: the list below shows the chosen status, so no panes (Naive UI's NTab). -->
      <NTab
        v-for="status in todoStatuses"
        :key="status"
        :name="status"
        :tab="t(`todos.tabs.${status}`)"
      />
    </NTabs>

    <PageState
      :loading="table.loading.value"
      :failed="table.failed.value"
      :empty="table.total.value === 0"
      :empty-title="t(`todos.empty.${table.status()}`)"
      :empty-icon="ListChecks"
      @retry="table.reload"
    >
      <DataTable
        :columns="columns"
        :rows="table.rows.value"
        :row-key="(todo: Todo) => todo.id"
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
.actions {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 8px;
}
</style>
