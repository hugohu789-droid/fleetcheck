<script setup lang="ts">
import { useEventListener } from '@vueuse/core'
import { NButton, NModal } from 'naive-ui'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { onBeforeRouteLeave, onBeforeRouteUpdate } from 'vue-router'

// Asks before a page with unsaved changes is left: for another page of the app with this dialog, for another site or
// a reload with the browser's own. Put it in a page opened by the router; `dirty` says whether anything would be lost.
const props = defineProps<{ dirty: boolean }>()
const { t } = useI18n()

const show = ref(false)
let answer: ((leave: boolean) => void) | null = null
function reply(leave: boolean) {
  show.value = false
  answer?.(leave)
  answer = null
}

function ask(): boolean | Promise<boolean> {
  if (!props.dirty) return true
  reply(false) // A second way out while the dialog is open takes the place of the first.
  show.value = true
  return new Promise((resolve) => (answer = resolve))
}
onBeforeRouteLeave(ask)
// Only another page of the same kind (another role), not a change of the query.
onBeforeRouteUpdate((to, from) => to.path === from.path || ask())
useEventListener(window, 'beforeunload', (event) => {
  if (props.dirty) event.preventDefault()
})
</script>

<template>
  <NModal
    :show="show"
    preset="card"
    :title="t('common.unsaved.title')"
    class="dialog"
    data-test="unsaved-dialog"
    @update:show="(open: boolean) => open || reply(false)"
  >
    <p>{{ t('common.unsaved.text') }}</p>
    <div class="actions">
      <NButton data-test="unsaved-stay" @click="reply(false)">
        {{ t('common.unsaved.stay') }}
      </NButton>
      <NButton type="error" data-test="unsaved-leave" @click="reply(true)">
        {{ t('common.unsaved.leave') }}
      </NButton>
    </div>
  </NModal>
</template>

<style scoped>
.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 16px;
}
</style>
