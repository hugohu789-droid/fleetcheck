<script setup lang="ts">
import { NTag } from 'naive-ui'

/**
 * Every status is shown through this tag (docs/frontend.md, Statuses and colours). The colour comes from
 * the theme through the Naive UI tag type, so light and dark both work; each module maps its codes to a
 * type and an i18n label.
 */
export type StatusType = 'success' | 'warning' | 'error' | 'info' | 'default'

defineProps<{ label: string; type: StatusType }>()
</script>

<template>
  <NTag :type="type" size="small" round :bordered="false" data-test="status-tag">{{ label }}</NTag>
</template>
