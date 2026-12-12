<script setup lang="ts">
import { NAlert, NButton, NModal, useMessage } from 'naive-ui'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'

import type { CreatedOrganisation } from '../types'

// The first Org Admin's temporary password, shown once (FR-T5): the API never sends it again, so the
// dialog says to pass it on now. They are asked to choose their own password after signing in (FR-A1).
defineProps<{ created: CreatedOrganisation | null }>()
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
    // The browser can refuse the clipboard (no permission, or not served over HTTPS): the password stays on
    // screen to copy by hand.
    message.error(t('organisations.created.copyFailed'))
  }
}
</script>

<template>
  <NModal
    v-model:show="show"
    preset="card"
    :title="t('organisations.created.title')"
    :mask-closable="false"
    class="dialog"
    data-test="password-dialog"
    @after-leave="left"
  >
    <template v-if="created">
      <p>
        {{
          t('organisations.created.body', {
            organisation: created.organisation.tradingName,
            name: created.firstAdmin.displayName,
          })
        }}
      </p>
      <dl class="credentials">
        <dt>{{ t('organisations.write.firstAdminEmail') }}</dt>
        <dd data-test="first-admin-email">{{ created.firstAdmin.email }}</dd>
        <dt>{{ t('organisations.created.password') }}</dt>
        <dd class="mono" data-test="temporary-password">
          {{ created.firstAdmin.temporaryPassword }}
        </dd>
      </dl>
      <NAlert type="warning" class="space">{{ t('organisations.created.once') }}</NAlert>
      <div class="actions">
        <NButton data-test="copy-password" @click="copy(created.firstAdmin.temporaryPassword)">
          {{ t(copied ? 'organisations.created.copied' : 'organisations.created.copy') }}
        </NButton>
        <NButton type="primary" data-test="password-done" @click="show = false">
          {{ t('organisations.created.done') }}
        </NButton>
      </div>
    </template>
  </NModal>
</template>

<style scoped>
.dialog {
  width: min(480px, calc(100vw - 32px));
}

.credentials {
  display: grid;
  grid-template-columns: max-content 1fr;
  gap: 4px 12px;
  margin: 16px 0;
}

.credentials dt {
  color: var(--fc-text-secondary);
}

.credentials dd {
  margin: 0;
  overflow-wrap: anywhere;
}

.mono {
  font-family: var(--fc-font-mono);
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
