<script setup lang="ts">
import { NButton, NPopconfirm, NSpin } from 'naive-ui'
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'

import { openFile } from '../api/files'
import type { StoredFile } from '../types'

// One photo: read when shown, opened large in its own tab.
const props = defineProps<{ file: StoredFile; canRemove: boolean; removing: boolean }>()
defineEmits<{ remove: [] }>()
const { t } = useI18n()

const url = ref<string | null>(null)
const failed = ref(false)
let gone = false
onMounted(async () => {
  try {
    const picture = await openFile(props.file.id)
    if (!gone) url.value = URL.createObjectURL(picture)
  } catch {
    failed.value = true
  }
})
onBeforeUnmount(() => {
  gone = true
  if (url.value) URL.revokeObjectURL(url.value)
})
</script>

<template>
  <li class="file" data-test="file">
    <a v-if="url" :href="url" target="_blank" rel="noopener" data-test="file-link">
      <img :src="url" :alt="file.fileName" class="picture" />
    </a>
    <p v-else-if="failed" class="picture empty" data-test="file-failed">
      {{ t('files.cannotOpen') }}
    </p>
    <div v-else class="picture empty"><NSpin size="small" /></div>
    <div class="line">
      <span class="name">{{ file.fileName }}</span>
      <NPopconfirm
        v-if="canRemove"
        :positive-text="t('files.remove')"
        :negative-text="t('files.cancel')"
        :positive-button-props="{ type: 'error' }"
        @positive-click="$emit('remove')"
      >
        <template #trigger>
          <NButton size="small" :loading="removing" :disabled="removing" data-test="remove-file">{{
            t('files.remove')
          }}</NButton>
        </template>
        {{ t('files.removeText') }}
      </NPopconfirm>
    </div>
  </li>
</template>

<style scoped>
.file {
  display: grid;
  gap: 8px;
}

.picture {
  display: block;
  max-width: 100%;
  max-height: 320px;
  border: 1px solid var(--fc-border);
  border-radius: 4px;
}

.empty {
  display: grid;
  place-items: center;
  min-height: 96px;
  margin: 0;
  color: var(--fc-text-secondary);
}

.line {
  display: flex;
  gap: 12px;
  align-items: center;
  justify-content: space-between;
}

.name {
  min-width: 0;
  overflow-wrap: anywhere;
  color: var(--fc-text-secondary);
}
</style>
