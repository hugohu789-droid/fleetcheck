<script setup lang="ts">
import { NButton, NCard, NPagination } from 'naive-ui'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import { FilesDrawer, withFiles, type StoredFile } from '@/modules/files'
import type { ApiSchema } from '@/shared/api/types'
import PageState from '@/shared/components/PageState.vue'
import { useLoad } from '@/shared/composables/useLoad'
import { formatDate } from '@/shared/utils/dates'

import { listLogEntries } from '../api/logEntries'
import { useEntryFiles } from '../composables/useEntryFiles'
import { formatMoney } from '../format'
import type { LogEntry } from '../types'

import LogEntryActions from './LogEntryActions.vue'
import LogEntryFormDrawer from './LogEntryFormDrawer.vue'
import LogEntrySummary from './LogEntrySummary.vue'
import RemoveEntryDialog from './RemoveEntryDialog.vue'

// What was done to and spent on the vehicle, as far as the user may see it: the API leaves out the rest.
const props = defineProps<{ vehicle: ApiSchema<'VehicleResponse'> }>()
// `changed`: an entry can add a reading, move the next service and change what a record cost; the page reads the
// vehicle again.
const emit = defineEmits<{ changed: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
// The API's rule: without vehicle:write, only on a vehicle assigned to the driver linked to the user.
const canAdd = computed(
  () =>
    (auth.hasPermission('cost:write') || auth.hasPermission('maintenance:write')) &&
    (auth.hasPermission('vehicle:write') || props.vehicle.assignedToMe),
)

const pageSize = 10
const page = ref(1)
const { data, loading, failed, reload } = useLoad(() =>
  listLogEntries({ vehicleId: props.vehicle.id, page: page.value, pageSize }),
)
// Read again for another vehicle, and after a compliance record was added, which can have made an entry.
watch(
  () => [props.vehicle.id, props.vehicle.records.length].join(),
  () => {
    if (page.value === 1) void reload()
    else page.value = 1
  },
  { immediate: true },
)
watch(page, reload)

const editing = ref<LogEntry | null>(null)
const formOpen = ref(false)
const removing = ref<LogEntry | null>(null)
function open(entry: LogEntry | null) {
  editing.value = entry
  formOpen.value = true
}
const { filesOf, openFiles } = useEntryFiles()
function filesChanged(id: string, files: StoredFile[]) {
  if (data.value) data.value = { ...data.value, items: withFiles(data.value.items, id, files) }
}
async function changed() {
  emit('changed')
  await reload()
  // The last entry of the last page was removed.
  if (data.value?.items.length === 0 && page.value > 1) page.value--
}
</script>

<template>
  <NCard :title="t('logEntries.cardTitle')" size="small" data-test="vehicle-log">
    <template v-if="canAdd" #header-extra>
      <NButton size="small" data-test="add-entry" @click="open(null)">{{
        t('logEntries.add')
      }}</NButton>
    </template>
    <PageState :loading="loading" :failed="failed" :empty="false" :empty-title="''" @retry="reload">
      <p v-if="data?.items.length === 0" class="none" data-test="no-entries">
        {{ t('logEntries.none') }}
      </p>
      <template v-else-if="data">
        <p class="total" data-test="log-total">
          {{ t('logEntries.total', { amount: formatMoney(data.totalAmount, data.currency) }) }}
        </p>
        <ul class="list" data-test="entries">
          <li v-for="entry in data.items" :key="entry.id" class="item" data-test="entry">
            <div class="line">
              <LogEntrySummary :entry="entry" />
              <strong v-if="entry.amount !== null" class="num" data-test="entry-amount">{{
                formatMoney(entry.amount, entry.currency)
              }}</strong>
            </div>
            <div class="line foot">
              <span class="num secondary">{{ formatDate(entry.date) }}</span>
              <LogEntryActions
                :entry="entry"
                @edit="open"
                @remove="(e) => (removing = e)"
                @files="openFiles"
              />
            </div>
          </li>
        </ul>
        <NPagination
          v-if="Number(data.total) > pageSize"
          v-model:page="page"
          :page-size="pageSize"
          :item-count="Number(data.total)"
          simple
          class="pages"
        />
      </template>
    </PageState>
    <p v-if="canAdd && !auth.filesEnabled" class="files-off" data-test="files-off">
      {{ t('files.off') }}
    </p>
    <LogEntryFormDrawer
      v-model:show="formOpen"
      :vehicle-id="vehicle.id"
      :plate="vehicle.plate"
      :entry="editing"
      @saved="changed"
      @stale="changed"
    />
    <RemoveEntryDialog v-model:entry="removing" @saved="changed" @stale="changed" />
    <FilesDrawer v-model:owner="filesOf" @changed="filesChanged" @stale="changed" />
  </NCard>
</template>

<style scoped>
.list {
  display: grid;
  gap: 12px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.item {
  display: grid;
  gap: 4px;
}

.item + .item {
  padding-top: 12px;
  border-top: 1px solid var(--fc-border);
}

.line {
  display: flex;
  gap: 12px;
  align-items: flex-start;
  justify-content: space-between;
}

/* On a phone three buttons go under the date together. */
.foot {
  flex-wrap: wrap;
  gap: 4px 12px;
}

.foot > :last-child {
  margin-left: auto;
}

.line > :first-child {
  min-width: 0;
  overflow-wrap: anywhere;
}

.none,
.total {
  margin: 0;
}

.total {
  margin-bottom: 12px;
}

.files-off {
  margin: 12px 0 0;
}

.files-off,
.none,
.secondary {
  color: var(--fc-text-secondary);
}

.num {
  white-space: nowrap;
}

.pages {
  justify-content: center;
  margin-top: 12px;
}
</style>
