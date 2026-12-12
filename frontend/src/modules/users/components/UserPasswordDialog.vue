<script setup lang="ts">
import { NAlert, NButton, NModal, useMessage } from 'naive-ui'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'

import type { UserWithPassword } from '../types'

// A user's temporary password, shown once (FR-U1): the API never sends it again. The user is asked to choose
// their own at their next sign-in (FR-A1).
defineProps<{ result: UserWithPassword | null }>()
const show = defineModel<boolean>('show', { required: true })
// Once the dialog has gone, so the page can drop the password from memory.
const emit = defineEmits<{ closed: [] }>()

const { t } = useI18n()
const message = useMessage()
const copied = ref(false)

function left() {
  copied.value = false
  emit('closed')
}

async function copy(password: string) {
  try {
    await navigator.clipboard.writeText(password)
    copied.value = true
  } catch {
    // The browser can refuse the clipboard (no permission, or not served over HTTPS).
    message.error(t('users.password.copyFailed'))
  }
}
</script>

<template>
  <NModal
    v-model:show="show"
    preset="card"
    :title="t('users.password.title')"
    :mask-closable="false"
    class="dialog"
    data-test="password-dialog"
    @after-leave="left"
  >
    <template v-if="result">
      <p>{{ t('users.password.body', { name: result.user.displayName }) }}</p>
      <dl class="details">
        <dt>{{ t('users.form.email') }}</dt>
        <dd data-test="password-email">{{ result.user.email }}</dd>
        <dt>{{ t('users.password.label') }}</dt>
        <dd class="mono" data-test="temporary-password">{{ result.temporaryPassword }}</dd>
      </dl>
      <NAlert type="warning">{{ t('users.password.once') }}</NAlert>
      <div class="actions">
        <NButton data-test="copy-password" @click="copy(result.temporaryPassword)">
          {{ t(copied ? 'users.password.copied' : 'users.password.copy') }}
        </NButton>
        <NButton type="primary" data-test="password-done" @click="show = false">
          {{ t('users.password.done') }}
        </NButton>
      </div>
    </template>
  </NModal>
</template>

<style scoped>
.dialog {
  width: min(480px, calc(100vw - 32px));
}

.details {
  display: grid;
  grid-template-columns: auto 1fr;
  gap: 4px 12px;
  margin: 12px 0;
}

.details dd {
  margin: 0;
  overflow-wrap: anywhere;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 16px;
}
</style>
