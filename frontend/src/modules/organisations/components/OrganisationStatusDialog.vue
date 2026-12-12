<script setup lang="ts">
import { NAlert, NButton, NFormItem, NInput, NModal, NSelect } from 'naive-ui'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { fieldErrors, problemCode } from '@/shared/api/errors'

import { changeOrganisationStatus } from '../api/organisations'
import { writeErrorMessage } from '../forms'
import { limits, organisationStatuses, type Organisation, type OrganisationStatus } from '../types'

// Sets an organisation's status, with an optional reason for the audit log (FR-T1). Suspending or
// cancelling signs its users out and stops them signing in, so the dialog says so before it is sent.
const props = defineProps<{ organisation: Organisation }>()
const show = defineModel<boolean>('show', { required: true })
// `stale`: the organisation changed since it was read (409 row-changed); the page reads it again.
const emit = defineEmits<{ saved: [organisation: Organisation]; stale: [] }>()

const { t } = useI18n()
const status = ref<OrganisationStatus | null>(null)
const reason = ref('')
const saving = ref(false)
const error = ref<string | null>(null)

watch(show, (open) => {
  if (!open) return
  status.value = null
  reason.value = ''
  error.value = null
})

const options = computed(() =>
  organisationStatuses
    .filter((s) => s !== props.organisation.status)
    .map((value) => ({ value, label: t(`organisations.statuses.${value}`) })),
)
const closesAccess = computed(() => status.value === 'suspended' || status.value === 'cancelled')
const tooLong = computed(() => reason.value.trim().length > limits.reason)

async function submit() {
  if (!status.value || tooLong.value) return
  saving.value = true
  error.value = null
  try {
    const saved = await changeOrganisationStatus(props.organisation.id, {
      status: status.value,
      reason: reason.value.trim() || null,
      rowVersion: props.organisation.rowVersion,
    })
    show.value = false
    emit('saved', saved)
  } catch (e) {
    // A 400 names the field the API refused: its text says why.
    error.value =
      Object.values(fieldErrors(e))[0] ??
      writeErrorMessage(e, () => false, t) ??
      t('organisations.write.failed')
    if (problemCode(e) === 'row-changed') emit('stale')
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <NModal
    v-model:show="show"
    preset="card"
    :title="t('organisations.status.title')"
    class="dialog"
    data-test="status-dialog"
  >
    <NAlert v-if="error" type="error" class="space" data-test="status-error">{{ error }}</NAlert>
    <NFormItem :label="t('organisations.status.newStatus')">
      <NSelect v-model:value="status" placeholder="" :options="options" data-test="status-choice" />
    </NFormItem>
    <NFormItem
      :label="t('organisations.status.reason')"
      :validation-status="tooLong ? 'error' : undefined"
      :feedback="tooLong ? t('organisations.write.tooLong', { max: limits.reason }) : undefined"
    >
      <NInput
        v-model:value="reason"
        type="textarea"
        placeholder=""
        :autosize="{ minRows: 2, maxRows: 4 }"
        data-test="status-reason"
      />
    </NFormItem>
    <NAlert v-if="closesAccess" type="warning" class="space" data-test="status-warning">
      {{ t('organisations.status.closesAccess') }}
    </NAlert>
    <div class="actions">
      <NButton :disabled="saving" @click="show = false">{{
        t('organisations.write.cancel')
      }}</NButton>
      <NButton
        type="primary"
        :loading="saving"
        :disabled="saving || !status || tooLong"
        data-test="status-submit"
        @click="submit"
      >
        {{ t('organisations.status.submit') }}
      </NButton>
    </div>
  </NModal>
</template>

<style scoped>
.dialog {
  width: min(480px, calc(100vw - 32px));
}

.space {
  margin-bottom: 16px;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
