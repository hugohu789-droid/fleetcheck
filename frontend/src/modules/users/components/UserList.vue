<script setup lang="ts">
import { refDebounced } from '@vueuse/core'
import { Users } from 'lucide-vue-next'
import { NButton, NInput, NSelect, NTag } from 'naive-ui'
import { computed, h, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { useRoleOptions } from '@/modules/roles'
import DataTable, { type DataColumn } from '@/shared/components/DataTable.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDateTime } from '@/shared/utils/dates'

import { useUsers } from '../composables/useUsers'
import {
  userStatuses,
  type User,
  type UserAction,
  type UserSource,
  type UserWithPassword,
} from '../types'

import UserActionDialog from './UserActionDialog.vue'
import UserFormDrawer from './UserFormDrawer.vue'
import UserPasswordDialog from './UserPasswordDialog.vue'

// A list of users (FR-U1 to FR-U3) with adding, editing, disabling, enabling and resetting a password: the Org
// Admin's own organisation, or the one the Super Admin has open (`source`). The buttons show only with `canWrite`;
// the API checks every write (CLAUDE.md, permissions). A shared account (FR-A4) has none: no organisation may change
// it, and the Super Admin's own path for it is not built yet. The page's own "add" button calls `add`.
const props = defineProps<{ source: UserSource; canWrite: boolean; adminsOnly?: boolean }>()
const { t } = useI18n()
const auth = useAuthStore()
const table = useUsers(props.source)

// The organisation's roles, for the form and the filter. The Super Admin, and a role without role:read, cannot read
// them: the first only adds Org Admins, and neither gets the filter.
const canReadRoles = computed(() => !props.adminsOnly && auth.hasPermission('role:read'))
const roleChoice = useRoleOptions()
if (canReadRoles.value) void roleChoice.reload()

// The drawer: adding (no user) or editing one.
const formOpen = ref(false)
const editing = ref<User | null>(null)
function openForm(user: User | null) {
  editing.value = user
  formOpen.value = true
  // Read again, so a role added or disabled since the page opened shows as it is now.
  if (canReadRoles.value) void roleChoice.reload()
}
const add = () => openForm(null)
defineExpose({ add })

// Disable, enable and reset, each confirmed first.
const actionOpen = ref(false)
const actionUser = ref<User | null>(null)
const action = ref<UserAction | null>(null)
function ask(user: User, chosen: UserAction) {
  actionUser.value = user
  action.value = chosen
  actionOpen.value = true
}

// A temporary password from a create or a reset, shown once, then dropped from the page.
const password = ref<UserWithPassword | null>(null)
const passwordOpen = ref(false)
function showPassword(result: UserWithPassword) {
  password.value = result
  passwordOpen.value = true
}
function actionDone(result: User | UserWithPassword) {
  if ('temporaryPassword' in result) showPassword(result)
  void table.reload()
}

// After a 409 (changed by someone else) or a 404, the list is read again, and an open drawer or dialog takes the user
// as now read, by ID (the change may have moved them out of this page or filter): trying once more then sends the
// current version, and the drawer shows the current fields. A user no longer there stays as held; their 404 is shown.
async function refreshHeld() {
  const reread = async (held: User | null) => {
    if (!held) return held
    try {
      return await props.source.get(held.id)
    } catch {
      return held
    }
  }
  const [edited, acted] = await Promise.all([
    reread(editing.value),
    reread(actionUser.value),
    table.reload(),
  ])
  // Only while the same user is still held: another one may have been opened before the answers came, and must not be
  // swapped for this one under the admin's click.
  if (edited && editing.value?.id === edited.id) editing.value = edited
  if (acted && actionUser.value?.id === acted.id) actionUser.value = acted
}

// The search box updates the URL once typing pauses, so each key press does not send a request.
const search = ref(table.query.value.filters.search ?? '')
const debouncedSearch = refDebounced(search, 300)
// Only on the page it was typed on: going to another organisation's page changes the URL before this list is gone.
const route = useRoute()
const openedPath = route.path
watch(debouncedSearch, (value) => {
  if (route.path === openedPath) void table.setFilter('search', value.trim() || undefined)
})
watch(
  () => table.query.value.filters.search,
  (value) => {
    if ((value ?? '') !== search.value.trim()) search.value = value ?? ''
  },
)

const statusOptions = computed(() =>
  userStatuses.map((value) => ({ value, label: t(`users.statuses.${value}`) })),
)
const roleOptions = computed(() =>
  roleChoice.roles.value
    .filter((role) => role.status === 'active')
    .map((role) => ({ value: role.id, label: role.name })),
)

function actionButtons(user: User) {
  if (!props.canWrite || user.isShared) return null
  const button = (label: string, test: string, onClick: () => void) =>
    h(
      NButton,
      { size: 'small', quaternary: true, 'data-test': `${test}-${user.id}`, onClick },
      () => label,
    )
  const editButton = props.source.update
    ? button(t('users.edit'), 'edit-user', () => openForm(user))
    : null
  // The own account is not disabled or reset here (the API refuses both): a reset would sign the admin out, with the
  // temporary password on a page that sign-out leaves. Their own password is changed on the profile page.
  if (user.id === auth.user?.id) return h('div', { class: 'row-actions' }, [editButton])
  return h('div', { class: 'row-actions' }, [
    editButton,
    user.status === 'active'
      ? button(t('users.actions.disable.open'), 'disable-user', () => ask(user, 'disable'))
      : button(t('users.actions.enable.open'), 'enable-user', () => ask(user, 'enable')),
    button(t('users.actions.reset-password.open'), 'reset-user', () => ask(user, 'reset-password')),
  ])
}

const columns = computed<DataColumn<User>[]>(() => [
  {
    key: 'displayName',
    title: t('users.columns.name'),
    sortField: 'displayName',
    render: (u) =>
      h('span', { class: 'name' }, [
        u.displayName,
        u.isShared
          ? h(NTag, { size: 'small', class: 'tag', 'data-test': 'shared-tag' }, () =>
              t('users.shared'),
            )
          : null,
      ]),
  },
  { key: 'email', title: t('users.columns.email'), sortField: 'email', render: (u) => u.email },
  {
    key: 'roles',
    title: t('users.columns.roles'),
    render: (u) => u.roles.map((role) => role.name).join(', '),
  },
  {
    key: 'status',
    title: t('users.columns.status'),
    render: (u) =>
      h(StatusTag, {
        label: t(`users.statuses.${u.status}`),
        type: u.status === 'active' ? 'success' : 'default',
      }),
  },
  {
    key: 'lastSignedInAt',
    title: t('users.columns.lastSignedIn'),
    sortField: 'lastSignedInAt',
    render: (u) =>
      h(
        'span',
        { class: 'num' },
        u.lastSignedInAt ? formatDateTime(u.lastSignedInAt) : t('users.neverSignedIn'),
      ),
  },
  { key: 'actions', title: t('users.columns.actions'), render: actionButtons },
])
</script>

<template>
  <div>
    <UserFormDrawer
      v-model:show="formOpen"
      :source="source"
      :user="editing"
      :admins-only="adminsOnly"
      :roles="roleChoice.roles.value"
      :roles-failed="roleChoice.failed.value"
      @created="(r) => (showPassword(r), void table.reload())"
      @saved="table.reload"
      @stale="refreshHeld"
    />
    <UserActionDialog
      v-model:show="actionOpen"
      :source="source"
      :user="actionUser"
      :action="action"
      @done="actionDone"
      @stale="refreshHeld"
    />
    <UserPasswordDialog v-model:show="passwordOpen" :result="password" @closed="password = null" />

    <div class="filters">
      <NInput
        v-model:value="search"
        clearable
        :placeholder="t('users.searchPlaceholder')"
        :input-props="{ 'aria-label': t('common.search') }"
        class="search"
        data-test="user-search"
      />
      <NSelect
        :value="table.query.value.filters.status ?? null"
        :options="statusOptions"
        clearable
        :placeholder="t('users.statusFilter')"
        :input-props="{ 'aria-label': t('users.statusFilter') }"
        class="select"
        data-test="user-status"
        @update:value="(v: string | null) => table.setFilter('status', v ?? undefined)"
      />
      <NSelect
        v-if="canReadRoles"
        :value="table.query.value.filters.role ?? null"
        :options="roleOptions"
        clearable
        :placeholder="t('users.roleFilter')"
        :input-props="{ 'aria-label': t('users.roleFilter') }"
        class="select"
        data-test="user-role"
        @update:value="(v: string | null) => table.setFilter('role', v ?? undefined)"
      />
    </div>

    <PageState
      :loading="table.loading.value"
      :failed="table.failed.value"
      :empty="table.total.value === 0"
      :empty-title="t('users.empty')"
      :empty-description="t('users.emptyHint')"
      :empty-icon="Users"
      @retry="table.reload"
    >
      <DataTable
        :columns="columns"
        :rows="table.rows.value"
        :row-key="(u: User) => u.id"
        :total="table.total.value"
        :page="table.query.value.page"
        :page-size="table.query.value.pageSize"
        :sort="table.query.value.sort"
        @update:page="table.setPage"
        @update:page-size="table.setPageSize"
        @update:sort="table.setSort"
      />
    </PageState>
  </div>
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

/* The cells are rendered by DataTable, so their classes need :deep. */
:deep(.name) {
  display: inline-flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
}

:deep(.row-actions) {
  display: flex;
  flex-wrap: wrap;
  gap: 4px;
}
</style>
