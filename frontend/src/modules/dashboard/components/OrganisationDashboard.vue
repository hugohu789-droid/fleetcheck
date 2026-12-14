<script setup lang="ts">
import { NCard, NSpin, NTable } from 'naive-ui'
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, type RouteLocationRaw } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { MyLicenceNotice } from '@/modules/drivers'
import { listTodos, type Todo } from '@/modules/todos'
import { complianceStatusType } from '@/modules/vehicles'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate } from '@/shared/utils/dates'

import { getDashboard, type Dashboard } from '../api/dashboard'

const { t } = useI18n()

// A role may have the dashboard without to-dos or vehicles (specs/roles-and-permissions.md, 3.5): then the to-dos are
// not read, and nothing links to a page the user cannot open.
const auth = useAuthStore()
const canReadTodos = computed(() => auth.hasPermission('todo:read'))
const canReadVehicles = computed(() => auth.hasPermission('vehicle:read'))

const dashboard = ref<Dashboard | null>(null)
// Null until read: the panel never says "none" for to-dos that were not asked for.
const todos = ref<Todo[] | null>(null)
const loading = ref(true)
const failed = ref(false)

// The first five open to-dos, by due date (specs/dashboard.md, Demo v1).
const todosShown = 5

// Permissions can change while the page is open, which reads it again; only the latest read counts.
let latest = 0

async function load() {
  const read = ++latest
  loading.value = true
  failed.value = false
  try {
    const [figures, open] = await Promise.all([
      getDashboard(),
      canReadTodos.value
        ? listTodos({ pageSize: todosShown, status: 'open', sort: 'dueDate' })
        : null,
    ])
    if (read !== latest) return
    dashboard.value = figures
    todos.value = open?.items ?? null
  } catch {
    if (read === latest) failed.value = true
  } finally {
    if (read === latest) loading.value = false
  }
}
onMounted(load)
watch(canReadTodos, load)

// Each card opens the Vehicles list with the matching filter (criterion 4).
interface Card {
  key: string
  count: number
  type: 'error' | 'warning' | 'default' | 'success'
  to: RouteLocationRaw
}
const cards = computed<Card[]>(() => {
  const d = dashboard.value
  if (!d) return []
  const vehicles = (query: Record<string, string>): RouteLocationRaw => ({
    name: 'vehicles',
    query,
  })
  return [
    {
      key: 'overdue',
      count: Number(d.complianceCounts.overdue),
      type: 'error',
      to: vehicles({ complianceStatus: 'overdue' }),
    },
    {
      key: 'dueSoon',
      count: Number(d.complianceCounts.dueSoon),
      type: 'warning',
      to: vehicles({ complianceStatus: 'due_soon' }),
    },
    {
      key: 'notRoadLegal',
      count: Number(d.notRoadLegalCount),
      type: 'error',
      to: vehicles({ notRoadLegal: 'true' }),
    },
    {
      key: 'unknown',
      count: Number(d.complianceCounts.unknown),
      type: 'default',
      to: vehicles({ complianceStatus: 'unknown' }),
    },
    {
      key: 'ok',
      count: Number(d.complianceCounts.ok),
      type: 'success',
      to: vehicles({ complianceStatus: 'ok' }),
    },
  ]
})

// Null without the right to see every driver's licence; each opens the Drivers list with its filter.
const licences = computed(() => {
  const counts = dashboard.value?.driverLicences
  if (!counts) return null
  return [
    { key: 'overdue', count: counts.overdue, type: 'error' as const, status: 'overdue' },
    { key: 'dueSoon', count: counts.dueSoon, type: 'warning' as const, status: 'due_soon' },
  ]
})
</script>

<template>
  <PageState
    :loading="loading && !dashboard"
    :failed="failed"
    :empty="false"
    :empty-title="''"
    @retry="load"
  >
    <div v-if="dashboard" class="dashboard">
      <MyLicenceNotice v-if="auth.user?.driver" />
      <component
        :is="canReadVehicles ? 'nav' : 'div'"
        :role="canReadVehicles ? undefined : 'group'"
        class="cards"
        :aria-label="t('dashboard.cardsLabel')"
      >
        <component
          :is="canReadVehicles ? RouterLink : 'div'"
          v-for="card in cards"
          :key="card.key"
          :to="canReadVehicles ? card.to : undefined"
          class="card"
          :data-test="`dashboard-card-${card.key}`"
        >
          <span class="count" data-test="dashboard-count">{{ card.count }}</span>
          <StatusTag :label="t(`dashboard.cards.${card.key}`)" :type="card.type" />
        </component>
      </component>

      <div class="panels">
        <NCard :title="t('dashboard.byObligation.title')" size="small">
          <NTable size="small" :single-line="false" data-test="dashboard-by-obligation">
            <thead>
              <tr>
                <th>{{ t('dashboard.byObligation.obligation') }}</th>
                <th>{{ t('dashboard.byObligation.dueSoon') }}</th>
                <th>{{ t('dashboard.byObligation.overdue') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="row in dashboard.dueByObligation" :key="row.obligationCode">
                <td>{{ row.obligationName }}</td>
                <td>{{ row.dueSoon }}</td>
                <td>{{ row.overdue }}</td>
              </tr>
            </tbody>
          </NTable>
        </NCard>

        <NCard :title="t('dashboard.next30Days.title')" size="small">
          <p v-if="dashboard.next30Days.length === 0" class="none">
            {{ t('dashboard.next30Days.none') }}
          </p>
          <ul v-else class="list" data-test="dashboard-next-30-days">
            <li
              v-for="item in dashboard.next30Days"
              :key="`${item.vehicleId}-${item.obligationName}`"
            >
              <span class="date">{{ formatDate(item.date) }}</span>
              <RouterLink
                v-if="canReadVehicles"
                :to="{ name: 'vehicle', params: { vehicleId: item.vehicleId } }"
                class="plate"
              >
                {{ item.plate }}
              </RouterLink>
              <span v-else class="plate">{{ item.plate }}</span>
              <span class="what">{{ item.obligationName }}</span>
              <StatusTag
                :label="t(`vehicles.complianceStatuses.${item.status}`)"
                :type="complianceStatusType[item.status] ?? 'default'"
              />
            </li>
          </ul>
        </NCard>

        <NCard v-if="canReadTodos && todos" :title="t('dashboard.todos.title')" size="small">
          <template #header-extra>
            <RouterLink :to="{ name: 'todos' }" data-test="dashboard-all-todos">{{
              t('dashboard.todos.all')
            }}</RouterLink>
          </template>
          <p v-if="todos.length === 0" class="none">{{ t('dashboard.todos.none') }}</p>
          <ul v-else class="list" data-test="dashboard-todos">
            <li v-for="todo in todos" :key="todo.id">
              <span class="date">{{ formatDate(todo.dueDate) }}</span>
              <span class="what">{{ todo.title }}</span>
            </li>
          </ul>
        </NCard>

        <NCard
          v-if="licences"
          :title="t('dashboard.driverLicences.title')"
          size="small"
          data-test="dashboard-licences"
        >
          <div class="licences">
            <RouterLink
              v-for="l in licences"
              :key="l.key"
              :to="{ name: 'drivers', query: { licenceStatus: l.status } }"
              class="card"
              :data-test="`dashboard-licences-${l.key}`"
            >
              <span class="count">{{ l.count }}</span>
              <StatusTag :label="t(`dashboard.driverLicences.${l.key}`)" :type="l.type" />
            </RouterLink>
          </div>
        </NCard>
      </div>
      <NSpin v-if="loading" size="small" />
    </div>
  </PageState>
</template>

<style scoped>
.dashboard {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

/* Two cards a row at 360 px, five across on a wide screen. */
.cards {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(140px, 40%), 1fr));
  gap: 12px;
}

.card {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 12px 16px;
  align-items: flex-start;
  border: 1px solid var(--fc-border);
  border-radius: 8px;
  background: var(--fc-surface);
  color: inherit;
  text-decoration: none;
}

.card:focus-visible {
  outline: 2px solid var(--fc-primary);
  outline-offset: 2px;
}

a.card:hover {
  border-color: var(--fc-primary);
}

.count {
  font-size: 1.75rem;
  font-weight: 600;
  line-height: 1.1;
}

.licences {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 12px;
}

.panels {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(300px, 100%), 1fr));
  gap: 16px;
}

.list {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.list li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 12px;
}

.date {
  min-width: 7.5em;
  font-variant-numeric: tabular-nums;
}

.plate {
  font-weight: 600;
}

.none {
  margin: 0;
}
</style>
