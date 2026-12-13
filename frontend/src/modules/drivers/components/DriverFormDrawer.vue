<script setup lang="ts">
import { NAlert, NButton, NForm, NFormItem, NInput, NSelect } from 'naive-ui'
import { computed, reactive, ref, shallowRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import { problemCode } from '@/shared/api/errors'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useChoices } from '@/shared/composables/useChoices'
import { useForm } from '@/shared/composables/useForm'

import { createDriver, findUsers, getDriver, linkDriver, renameDriver } from '../api/drivers'
import { driverWriteError } from '../errors'
import { nameMaxLength, type DriverDetail } from '../types'

// Adds a driver, or edits one (FR-V4). The linked user shows to holders of user:write only, and is a request of its
// own, since the API asks for that permission too.
const props = defineProps<{ driver?: DriverDetail }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: [driver: DriverDetail] }>()

const { t } = useI18n()
const auth = useAuthStore()
const canLink = computed(() => auth.hasPermission('user:write') && auth.hasPermission('user:read'))
const users = useChoices(findUsers)

// The driver as last stored: the one being edited, or a new one once it is created. When a new driver's link is
// refused, the driver is there already, and trying again must not add a second one.
const stored = shallowRef<DriverDetail | null>(null)
const form = reactive({ name: '', userId: null as string | null })
const saving = ref(false)
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm([
  'name',
  'userId',
] as const)

function fill(driver: DriverDetail | null) {
  stored.value = driver
  form.name = driver?.name ?? ''
  form.userId = driver?.user?.id ?? null
  const user = driver?.user
  if (canLink.value) users.start(user ? { value: user.id, label: user.displayName } : undefined)
}

watch(show, (open) => {
  if (!open) return
  fill(props.driver ?? null)
  clearErrors()
})

/** Stores what changed, and keeps the driver as it is after each request. */
async function save(name: string): Promise<DriverDetail> {
  let driver = stored.value
  if (!driver) driver = await createDriver(name)
  else if (driver.name !== name) driver = await renameDriver(driver.id, name, driver.rowVersion)
  stored.value = driver
  if (canLink.value && form.userId !== (driver.user?.id ?? null)) {
    driver = await linkDriver(driver.id, form.userId, driver.rowVersion)
    stored.value = driver
  }
  return driver
}

async function submit() {
  clearErrors()
  const name = form.name.trim()
  if (!name) fieldErrors.name = t('drivers.form.required')
  else if (name.length > nameMaxLength)
    fieldErrors.name = t('drivers.form.tooLong', { max: nameMaxLength })
  if (fieldErrors.name) return

  const before = stored.value
  saving.value = true
  try {
    const saved = await save(name)
    show.value = false
    emit('saved', saved)
  } catch (e) {
    if (!showServerErrors(e)) formError.value = driverWriteError(e, t)
    if (problemCode(e) === 'row-changed' && stored.value) {
      // The form shows the other person's change, and trying again sends the current version.
      const current = await getDriver(stored.value.id).catch(() => null)
      if (current) fill(current)
    }
    // The first request was stored, or the driver was read again: the page behind shows it.
    if (stored.value && stored.value !== before) emit('saved', stored.value)
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <FormDrawer
    v-model:show="show"
    :title="t(driver ? 'drivers.form.editTitle' : 'drivers.form.addTitle')"
  >
    <NForm @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <NFormItem
        :label="t('drivers.form.name')"
        :validation-status="fieldErrors.name ? 'error' : undefined"
        :feedback="fieldErrors.name"
        data-test="name-item"
      >
        <NInput
          v-model:value="form.name"
          placeholder=""
          :input-props="{ name: 'name', 'aria-label': t('drivers.form.name') }"
          data-test="driver-name"
        />
      </NFormItem>
      <template v-if="canLink">
        <NFormItem
          :label="t('drivers.form.user')"
          :validation-status="fieldErrors.userId ? 'error' : undefined"
          :feedback="fieldErrors.userId"
          data-test="userId-item"
        >
          <NSelect
            v-model:value="form.userId"
            filterable
            remote
            clearable
            :placeholder="t('drivers.noUser')"
            :options="users.options.value"
            :loading="users.loading.value"
            :input-props="{ 'aria-label': t('drivers.form.user') }"
            data-test="driver-user"
            @search="users.search"
          />
        </NFormItem>
        <p class="hint">{{ t('drivers.form.userHint') }}</p>
        <NAlert v-if="users.failed.value" type="error" class="error" data-test="choices-failed">{{
          t('drivers.form.choicesFailed')
        }}</NAlert>
      </template>
      <div class="actions">
        <NButton :disabled="saving" data-test="cancel" @click="show = false">{{
          t('drivers.form.cancel')
        }}</NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving"
          data-test="submit"
          >{{ t(driver ? 'drivers.form.save' : 'drivers.form.add') }}</NButton
        >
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
