<script setup lang="ts">
import { ArrowLeft, ShieldCheck } from 'lucide-vue-next'
import {
  NAlert,
  NButton,
  NForm,
  NFormItem,
  NIcon,
  NInput,
  NRadio,
  NRadioGroup,
  useMessage,
  type FormInst,
  type FormRules,
} from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRouter } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { problemCode } from '@/shared/api/errors'
import EmptyState from '@/shared/components/EmptyState.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import UnsavedChangesDialog from '@/shared/components/UnsavedChangesDialog.vue'
import { useForm } from '@/shared/composables/useForm'

import { createRole, setRoleStatus, updateRole, updateTemplate } from '../api/roles'
import { useRoleEditor } from '../composables/useRoleEditor'
import { roleWriteError } from '../errors'
import { withinScope } from '../permissions'
import { nameMaxLength, newRoleId, vehicleScopes, type Role, type VehicleScope } from '../types'

import PermissionTree from './PermissionTree.vue'

// Edits one of the organisation's roles or, for the Super Admin, one template; or makes a new role, empty or filled
// from another (specs/roles-and-permissions.md, 3.5). Read-only without the permission to write, and for a built-in
// role of a shared test organisation.
const props = defineProps<{ roleId: string; templates: boolean; copyOf?: string }>()

const { t } = useI18n()
const router = useRouter()
const message = useMessage()
const auth = useAuthStore()
const { data, loading, failed, notFound, reload } = useRoleEditor(
  props.roleId,
  props.templates,
  props.copyOf,
)

const isNew = computed(() => !props.templates && props.roleId === newRoleId)
const role = computed(() => data.value?.role ?? null)
const held = computed(() => data.value?.role ?? data.value?.template ?? null)
const canWrite = computed(() => props.templates || auth.hasPermission('role:write'))
const readonly = computed(() => !canWrite.value || role.value?.isLocked === true)

const formRef = ref<FormInst | null>(null)
const form = reactive({
  name: '',
  vehicleScope: 'all' as VehicleScope,
  permissions: [] as string[],
})
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm([
  'name',
  'vehicleScope',
  'permissions',
] as const)
// Each read fills the form: the first one, and the one after a 409, so saving again cannot quietly undo the other change.
watch(data, (read) => {
  if (!read) return
  form.name = read.name
  form.vehicleScope = read.vehicleScope
  form.permissions = [...read.permissions]
})
void reload()

// Whether leaving loses something. `held` is the role as stored; a new role has none, so `data`, what it started from,
// stands in. Not `data` for both: a status change puts what is typed in it. A session that ended goes to the sign-in page unasked.
const snapshot = (of: { name: string; vehicleScope: string; permissions: string[] }) =>
  JSON.stringify([of.name.trim(), of.vehicleScope, [...of.permissions].sort()])
const created = ref(false)
const isDirty = computed(() => {
  if (!data.value || readonly.value || created.value || !auth.isSignedIn) return false
  return snapshot(form) !== snapshot(held.value ?? data.value)
})

// The Organisation Admin role always reaches every vehicle (3.6).
const isAdminRole = computed(() => held.value?.isProtected ?? false)
/** Choosing "assigned" also unticks what such a role may not hold; the tree locks it. */
function chooseScope(scope: VehicleScope) {
  form.vehicleScope = scope
  form.permissions = withinScope(form.permissions, scope, data.value!.menus) // The form shows only with data.
}

const triggers = ['blur', 'input', 'change']
const rules = computed<FormRules>(() => ({
  name: [
    {
      trigger: triggers,
      validator: (_rule: unknown, value: string) => {
        const length = value.trim().length
        if (length === 0) return new Error(t('roles.editor.required'))
        if (length > nameMaxLength)
          return new Error(t('roles.editor.tooLong', { max: nameMaxLength }))
        return true
      },
    },
  ],
  permissions: [
    {
      trigger: triggers,
      validator: (_rule: unknown, value: string[]) =>
        value.length > 0 ? true : new Error(t('roles.editor.permissionsRequired')),
    },
  ],
}))

const saving = ref(false)
/** Runs one write; a refusal is shown, and a role changed by someone else is read again. */
async function write(action: () => Promise<void>) {
  clearErrors()
  saving.value = true
  try {
    await action()
  } catch (e) {
    // Only a 400 that names fields is the server's text; the others have their own message.
    const shown = !problemCode(e) && showServerErrors(e)
    if (!shown) formError.value = roleWriteError(e, t)
    if (problemCode(e) === 'row-changed') await reload()
  } finally {
    saving.value = false
  }
}

async function submit() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is wrong; nothing is sent.
  }
  await write(async () => {
    const name = form.name.trim()
    const { vehicleScope } = form
    const permissions = [...form.permissions]
    if (!held.value) {
      const role = await createRole({ name, vehicleScope, permissions })
      created.value = true // Saved, so nothing is lost by going to its own page.
      message.success(t('roles.editor.created'))
      await router.replace({ name: 'role', params: { roleId: role.id } })
      return
    }
    const request = { name, vehicleScope, permissions, rowVersion: held.value.rowVersion }
    if (props.templates) {
      const template = await updateTemplate(held.value.id, request)
      data.value = {
        ...data.value!,
        template,
        name: template.name,
        vehicleScope: template.vehicleScope as VehicleScope, // One of the two.
        permissions: template.permissions,
      } // Read before.
      message.success(t('roles.editor.templateSaved'))
    } else {
      show(await updateRole(held.value.id, request))
      message.success(t('roles.editor.saved'))
    }
  })
}

// A write answers the role as it now is, so the page shows it without reading it again.
function show(changed: Role) {
  data.value = {
    ...data.value!,
    role: changed,
    name: changed.name,
    vehicleScope: changed.vehicleScope as VehicleScope, // One of the two.
    permissions: changed.permissions,
  } // As above.
}

function toggleStatus() {
  return write(async () => {
    const current = role.value! // The button shows only with a role.
    const changed = await setRoleStatus(current, current.status === 'active' ? 'disable' : 'enable')
    // Only the status changed: what is typed and not yet saved stays.
    const typed = {
      name: form.name,
      vehicleScope: form.vehicleScope,
      permissions: [...form.permissions],
    }
    data.value = { ...data.value!, role: changed, ...typed } // As above.
    message.success(t(`roles.editor.${changed.status === 'active' ? 'enabled' : 'disabled'}`))
  })
}

const title = computed(() => {
  if (isNew.value) return t('roles.editor.newTitle')
  return held.value?.name ?? t('roles.editor.title')
})
const subtitle = computed(() =>
  data.value?.copiedFrom ? t('roles.copyOf', { name: data.value.copiedFrom }) : undefined,
)
</script>

<template>
  <section>
    <UnsavedChangesDialog :dirty="isDirty" />
    <RouterLink :to="{ name: 'roles' }" class="back" data-test="back-to-list">
      <NIcon aria-hidden="true"><ArrowLeft /></NIcon>
      {{ t('roles.editor.back') }}
    </RouterLink>
    <PageHeader :title="title" :subtitle="subtitle">
      <template v-if="role" #actions>
        <StatusTag
          :label="t(`roles.statuses.${role.status}`)"
          :type="role.status === 'active' ? 'success' : 'default'"
        />
        <NButton
          v-if="!readonly && !role.isProtected"
          :disabled="saving"
          data-test="toggle-status"
          @click="toggleStatus"
        >
          {{ role.status === 'active' ? t('roles.editor.disable') : t('roles.editor.enable') }}
        </NButton>
      </template>
    </PageHeader>

    <EmptyState
      v-if="notFound || (isNew && !canWrite)"
      :icon="ShieldCheck"
      :title="t('roles.editor.notFound')"
      :description="t('roles.editor.notFoundHint')"
    />
    <PageState
      v-else
      :loading="loading"
      :failed="failed"
      :empty="false"
      :empty-title="''"
      @retry="reload"
    >
      <NForm
        v-if="data"
        ref="formRef"
        :model="form"
        :rules="rules"
        data-test="role-form"
        @submit.prevent="submit"
      >
        <NAlert v-if="role?.isLocked" type="info" class="alert" data-test="role-locked">
          {{ t('roles.editor.locked') }}
        </NAlert>
        <NAlert v-if="templates" type="info" class="alert">{{ t('roles.templates.note') }}</NAlert>
        <NAlert v-if="formError" type="error" class="alert" data-test="form-error">
          {{ formError }}
        </NAlert>
        <NFormItem
          :label="t('roles.editor.name')"
          path="name"
          :validation-status="fieldErrors.name ? 'error' : undefined"
          :feedback="fieldErrors.name"
        >
          <NInput
            v-model:value="form.name"
            :disabled="readonly"
            class="name"
            data-test="role-name"
          />
        </NFormItem>
        <NFormItem
          :label="t('roles.editor.vehicleScope')"
          path="vehicleScope"
          :validation-status="fieldErrors.vehicleScope ? 'error' : undefined"
          :feedback="fieldErrors.vehicleScope"
        >
          <div>
            <NRadioGroup
              :value="form.vehicleScope"
              :disabled="readonly || isAdminRole"
              name="vehicle-scope"
              data-test="vehicle-scope"
              @update:value="chooseScope"
            >
              <div class="scopes">
                <NRadio
                  v-for="scope in vehicleScopes"
                  :key="scope"
                  :value="scope"
                  :data-test="`scope-${scope}`"
                >
                  {{ t(`roles.scopes.${scope}`) }}
                </NRadio>
              </div>
            </NRadioGroup>
            <p v-if="isAdminRole || form.vehicleScope === 'assigned'" class="note caption">
              {{ t(isAdminRole ? 'roles.editor.scopeKept' : 'roles.editor.scopeAssigned') }}
            </p>
          </div>
        </NFormItem>
        <NFormItem
          :label="t('roles.editor.permissions')"
          path="permissions"
          :validation-status="fieldErrors.permissions ? 'error' : undefined"
          :feedback="fieldErrors.permissions"
        >
          <PermissionTree
            v-model="form.permissions"
            :menus="data.menus"
            :is-admin-role="isAdminRole"
            :vehicle-scope="form.vehicleScope"
            :readonly="readonly"
          />
        </NFormItem>
        <div v-if="!readonly" class="actions">
          <NButton
            type="primary"
            attr-type="submit"
            :loading="saving"
            :disabled="saving"
            data-test="save-role"
          >
            {{ isNew ? t('roles.editor.create') : t('roles.editor.save') }}
          </NButton>
        </div>
      </NForm>
    </PageState>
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

.alert {
  margin-bottom: 16px;
}

.name {
  max-width: 360px;
}

.scopes {
  display: flex;
  flex-wrap: wrap;
  gap: 8px 24px;
}

.note {
  margin: 4px 0 0;
  color: var(--fc-text-secondary);
}

.actions {
  display: flex;
  justify-content: flex-end;
}
</style>
