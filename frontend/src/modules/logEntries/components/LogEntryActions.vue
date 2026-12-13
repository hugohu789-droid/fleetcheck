<script setup lang="ts">
import { NButton } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import { FilesButton } from '@/modules/files'

import type { LogEntry } from '../types'

// Changing is offered when the API says the user may change the entry: whose, for how long and on which vehicle are its rules.
defineProps<{ entry: LogEntry }>()
defineEmits<{ edit: [entry: LogEntry]; remove: [entry: LogEntry]; files: [entry: LogEntry] }>()
const { t } = useI18n()
</script>

<template>
  <span class="actions">
    <FilesButton :files="entry.files" :can-change="entry.canChange" @open="$emit('files', entry)" />
    <template v-if="entry.canChange">
      <NButton size="small" data-test="edit-entry" @click="$emit('edit', entry)">{{
        t('logEntries.edit')
      }}</NButton>
      <NButton size="small" data-test="remove-entry" @click="$emit('remove', entry)">{{
        t('logEntries.remove')
      }}</NButton>
    </template>
  </span>
</template>

<style scoped>
.actions {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 8px;
}
</style>
