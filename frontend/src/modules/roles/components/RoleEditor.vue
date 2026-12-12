<script setup lang="ts">
import { ArrowLeft, ShieldCheck } from 'lucide-vue-next'
import {
  NAlert,
  NButton,
  NForm,
  NFormItem,
  NIcon,
  NInput,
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
import { useForm } from '@/shared/composables/useForm'

import { createRole, setRoleStatus, updateRole, updateTemplate } from '../api/roles'
import { useRoleEditor } from '../composables/useRoleEditor'
import { roleWriteError } from '../errors'
import { nameMaxLength, newRoleId, type Role } from '../types'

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
const form = reactive({ name: '', permissions: [] as string[] })
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm([
  'name',
  'permissions',
] as const)
// Each read fills the form: the first one, and the one after a 409, so saving again cannot quietly undo the other change.
watch(data, (read) => {
  if (!read) return
  form.name = read.name
  form.permissions = [...read.permissions]
})
void reload()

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
    const permissions = [...form.permissions]
    if (!held.value) {
      const created = await createRole(name, permissions)
      message.success(t('roles.editor.created'))
      await router.replace({ name: 'role', params: { roleId: created.id } })
      return
    }
    const request = { name, permissions, rowVersion: held.value.rowVersion }
    if (props.templates) {
      const template = await updateTemplate(held.value.id, request)
      data.value = {
        ...data.value!,
        template,
        name: template.name,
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
    permissions: changed.permissions,
  } // As above.
}

function toggleStatus() {
  return write(async () => {
    const current = role.value! // The button shows only with a role.
    const changed = await setRoleStatus(current, current.status === 'active' ? 'disable' : 'enable')
    // Only the status changed: what is typed and not yet saved stays.
    const typed = { name: form.name, permissions: [...form.permissions] }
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
          :label="t('roles.editor.permissions')"
          path="permissions"
          :validation-status="fieldErrors.permissions ? 'error' : undefined"
          :feedback="fieldErrors.permissions"
        >
          <PermissionTree
            v-model="form.permissions"
            :menus="data.menus"
            :is-admin-role="held?.isProtected ?? false"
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

.actions {
  display: flex;
  justify-content: flex-end;
}
</style>
