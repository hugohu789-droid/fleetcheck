<script setup lang="ts">
import { NButton } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'

import type { StoredFile } from '../types'

// Opens the photos of an entry or a record. Not there where files are off, nor with nothing to see or add.
defineProps<{ files: StoredFile[]; canChange: boolean }>()
defineEmits<{ open: [] }>()
const { t } = useI18n()
const auth = useAuthStore()
</script>

<template>
  <NButton
    v-if="auth.filesEnabled && (files.length > 0 || canChange)"
    size="small"
    data-test="open-files"
    @click="$emit('open')"
  >
    {{ files.length > 0 ? t('files.open', { count: files.length }) : t('files.add') }}
  </NButton>
</template>
