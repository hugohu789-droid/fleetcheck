<script setup lang="ts">
import { NAlert, NButton, NModal } from 'naive-ui'
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { errorStatus, problemCode } from '@/shared/api/errors'

import { userWriteError } from '../errors'
import type { User, UserAction, UserSource, UserWithPassword } from '../types'

// Confirms disabling, enabling or resetting a user's password (FR-U1) before it is sent: disabling and a reset
// each sign the user out everywhere, so the dialog says so.
const props = defineProps<{
  source: UserSource
  user: User | null
  action: UserAction | null
}>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ done: [result: User | UserWithPassword]; stale: [] }>()

const { t } = useI18n()
const saving = ref(false)
const error = ref<string | null>(null)

watch(show, (open) => {
  if (open) error.value = null
})

async function confirm() {
  if (!props.user || !props.action) return
  saving.value = true
  error.value = null
  try {
    emit('done', await props.source.runAction(props.user.id, props.action, props.user.rowVersion))
    show.value = false
  } catch (e) {
    // Changed by someone else, or gone: the page reads the list again (and this user with it).
    if (problemCode(e) === 'row-changed' || errorStatus(e) === 404) emit('stale')
    error.value = userWriteError(e, t)
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <NModal
    v-model:show="show"
    preset="card"
    :title="action ? t(`users.actions.${action}.title`) : ''"
    class="dialog"
    data-test="action-dialog"
  >
    <p v-if="user && action" data-test="action-text">
      {{ t(`users.actions.${action}.text`, { name: user.displayName }) }}
    </p>
    <NAlert v-if="error" type="error" class="error" data-test="action-error">{{ error }}</NAlert>
    <div class="actions">
      <NButton :disabled="saving" data-test="action-cancel" @click="show = false">
        {{ t('users.form.cancel') }}
      </NButton>
      <NButton
        :type="action === 'disable' ? 'error' : 'primary'"
        :loading="saving"
        :disabled="saving"
        data-test="action-confirm"
        @click="confirm"
      >
        {{ action ? t(`users.actions.${action}.confirm`) : '' }}
      </NButton>
    </div>
  </NModal>
</template>

<style scoped>
.dialog {
  width: min(480px, calc(100vw - 32px));
}

.error {
  margin-top: 12px;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 16px;
}
</style>
