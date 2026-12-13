<script setup lang="ts">
import { NButton } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import type { LogEntry } from '../types'

// Shown when the API says the user may change the entry: whose, for how long and on which vehicle are its rules.
defineProps<{ entry: LogEntry }>()
defineEmits<{ edit: [entry: LogEntry]; remove: [entry: LogEntry] }>()
const { t } = useI18n()
</script>

<template>
  <span v-if="entry.canChange" class="actions">
    <NButton size="small" data-test="edit-entry" @click="$emit('edit', entry)">{{
      t('logEntries.edit')
    }}</NButton>
    <NButton size="small" data-test="remove-entry" @click="$emit('remove', entry)">{{
      t('logEntries.remove')
    }}</NButton>
  </span>
</template>

<style scoped>
.actions {
  display: inline-flex;
  gap: 8px;
}
</style>
