<script setup lang="ts">
import {
  NAlert,
  NButton,
  NCheckbox,
  NCheckboxGroup,
  NForm,
  NFormItem,
  NInput,
  NSpace,
  type FormInst,
  type FormRules,
} from 'naive-ui'
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import type { Role } from '@/modules/roles'
import { errorStatus, problemCode } from '@/shared/api/errors'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useForm } from '@/shared/composables/useForm'

import { userWriteError } from '../errors'
import { limits, type User, type UserSource, type UserWithPassword } from '../types'

// Adds a user to the organisation, or edits one (FR-U1): with `user` it edits, without it creates. The email is
// set once, on create. `roles` are the organisation's; a disabled one is offered only to a user who has it, who may
// keep it. With `adminsOnly` it adds an Org Admin, with no roles to choose (the Super Admin, task 3).
const props = defineProps<{
  source: UserSource
  user?: User | null
  adminsOnly?: boolean
  roles: Role[]
  rolesFailed: boolean
}>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ created: [created: UserWithPassword]; saved: [user: User]; stale: [] }>()

const { t } = useI18n()
const editing = computed(() => Boolean(props.user))
const addLabel = computed(() => t(props.adminsOnly ? 'users.form.addAdmin' : 'users.form.add'))
const saving = ref(false)
const formRef = ref<FormInst | null>(null)
const form = reactive({
  email: '',
  displayName: '',
  phone: '',
  jobTitle: '',
  roles: [] as string[],
})
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm([
  'email',
  'displayName',
  'phone',
  'jobTitle',
  'roles',
] as const)

const heldRoles = computed(() => (props.user?.roles ?? []).map((role) => role.id))
const roleOptions = computed(() => {
  const offered = props.roles.filter(
    (role) => role.status === 'active' || heldRoles.value.includes(role.id),
  )
  return offered.map((role) => {
    // An organisation may have had its own "Driver" before the built-in one came: the two are told apart here.
    const hasTwin = offered.some(
      (r) => r.id !== role.id && r.name.toLowerCase() === role.name.toLowerCase(),
    )
    const name =
      hasTwin && role.templateCode ? t('users.form.roleBuiltIn', { name: role.name }) : role.name
    return {
      id: role.id,
      code: role.code,
      label: role.status === 'active' ? name : t('users.form.roleDisabled', { name }),
    }
  })
})
// One role that covers all vehicles lifts the limit of every other (specs/roles-and-permissions.md, 3.4), which is easy
// to choose by mistake for a driver. A disabled role grants nothing, so it neither limits nor lifts.
const liftsLimit = computed(() => {
  const scopes = props.roles
    .filter((role) => role.status === 'active' && form.roles.includes(role.id))
    .map((role) => role.vehicleScope)
  return scopes.includes('assigned') && scopes.includes('all')
})

function fill() {
  form.displayName = props.user?.displayName ?? ''
  form.phone = props.user?.phone ?? ''
  form.jobTitle = props.user?.jobTitle ?? ''
  form.roles = props.user ? [...heldRoles.value] : [] // Chosen by the admin: a role ticked for them is easily left on.
}

// Each time the drawer opens it starts from the user, or empty.
watch(show, (open) => {
  if (!open) return
  form.email = ''
  fill()
  clearErrors()
  formRef.value?.restoreValidation()
})

// The user read again after a 409 (the page's refreshHeld): the fields show what is now stored, not what was typed
// over the old copy, so saving again cannot quietly undo the other change. The 409's message stays on screen.
watch(
  () => props.user?.rowVersion,
  (version, before) => {
    if (show.value && props.user && version !== before) fill()
  },
)

const triggers = ['blur', 'input', 'change']
const text = (required: boolean, max: number) => ({
  trigger: triggers,
  validator: (_rule: unknown, value: string) => {
    const length = value.trim().length
    if (required && length === 0) return new Error(t('users.form.required'))
    return length <= max ? true : new Error(t('users.form.tooLong', { max }))
  },
})
// The API's checks (specs/users.md): the email's shape, the lengths, and at least one role.
const rules = computed<FormRules>(() => ({
  email: editing.value
    ? []
    : [
        {
          trigger: triggers,
          validator: (_rule: unknown, value: string) => {
            const v = value.trim()
            const at = v.indexOf('@')
            const valid =
              v.length <= limits.email &&
              !/\s/.test(v) &&
              at > 0 &&
              at === v.lastIndexOf('@') &&
              at < v.length - 1
            return valid ? true : new Error(t('users.form.emailInvalid'))
          },
        },
      ],
  displayName: [text(true, limits.displayName)],
  phone: [text(false, limits.phone)],
  jobTitle: [text(false, limits.jobTitle)],
  roles: [
    {
      trigger: triggers,
      validator: (_rule: unknown, value: string[]) =>
        value.length > 0 || props.adminsOnly ? true : new Error(t('users.form.rolesRequired')),
    },
  ],
}))

const optional = (value: string) => (value.trim() === '' ? null : value.trim())

async function submit() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is wrong; nothing is sent.
  }
  clearErrors()
  saving.value = true
  const fields = {
    displayName: form.displayName.trim(),
    phone: optional(form.phone),
    jobTitle: optional(form.jobTitle),
    roles: [...form.roles],
  }
  try {
    if (props.user) {
      if (!props.source.update) return // No edit here, so nothing opens the drawer with a user.
      emit(
        'saved',
        await props.source.update(props.user.id, { ...fields, rowVersion: props.user.rowVersion }),
      )
    } else {
      emit('created', await props.source.create({ ...fields, email: form.email.trim() }))
    }
    show.value = false
  } catch (e) {
    // Changed by someone else, or gone: the page reads the list again (and this user with it).
    if (problemCode(e) === 'row-changed' || errorStatus(e) === 404) emit('stale')
    formError.value = showServerErrors(e) ? formError.value : userWriteError(e, t)
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <FormDrawer v-model:show="show" :title="editing ? t('users.form.editTitle') : addLabel">
    <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">
        {{ formError }}
      </NAlert>
      <NFormItem
        v-if="!editing"
        :label="t('users.form.email')"
        path="email"
        :validation-status="fieldErrors.email ? 'error' : undefined"
        :feedback="fieldErrors.email"
      >
        <NInput
          v-model:value="form.email"
          :input-props="{ type: 'email', autocomplete: 'off' }"
          data-test="user-email"
        />
      </NFormItem>
      <NFormItem
        :label="t('users.form.displayName')"
        path="displayName"
        :validation-status="fieldErrors.displayName ? 'error' : undefined"
        :feedback="fieldErrors.displayName"
      >
        <NInput v-model:value="form.displayName" data-test="user-name" />
      </NFormItem>
      <NFormItem
        :label="t('users.form.phone')"
        path="phone"
        :validation-status="fieldErrors.phone ? 'error' : undefined"
        :feedback="fieldErrors.phone"
      >
        <NInput v-model:value="form.phone" data-test="user-phone" />
      </NFormItem>
      <NFormItem
        :label="t('users.form.jobTitle')"
        path="jobTitle"
        :validation-status="fieldErrors.jobTitle ? 'error' : undefined"
        :feedback="fieldErrors.jobTitle"
      >
        <NInput v-model:value="form.jobTitle" data-test="user-job-title" />
      </NFormItem>
      <NFormItem
        v-if="!adminsOnly"
        :label="t('users.form.roles')"
        path="roles"
        :validation-status="fieldErrors.roles ? 'error' : undefined"
        :feedback="fieldErrors.roles"
      >
        <NAlert v-if="roles.length === 0 && rolesFailed" type="error" data-test="roles-failed">
          {{ t('users.form.rolesFailed') }}
        </NAlert>
        <NCheckboxGroup v-else v-model:value="form.roles" data-test="user-roles">
          <NSpace vertical>
            <NCheckbox
              v-for="role in roleOptions"
              :key="role.id"
              :value="role.id"
              :label="role.label"
              :data-test="`role-${role.code}`"
            />
          </NSpace>
        </NCheckboxGroup>
      </NFormItem>
      <NAlert v-if="liftsLimit" type="warning" class="error" data-test="roles-lift-limit">
        {{ t('users.form.rolesLiftLimit') }}
      </NAlert>
      <p v-if="!editing" class="hint">{{ t('users.form.passwordHint') }}</p>
      <div class="actions">
        <NButton :disabled="saving" data-test="cancel" @click="show = false">
          {{ t('users.form.cancel') }}
        </NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving"
          data-test="submit"
        >
          {{ editing ? t('users.form.save') : addLabel }}
        </NButton>
      </div>
    </NForm>
  </FormDrawer>
</template>

<style scoped>
.error {
  margin-bottom: 16px;
}

.hint {
  margin: 0 0 16px;
  color: var(--fc-text-secondary);
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
