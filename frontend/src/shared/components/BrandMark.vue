<script setup lang="ts">
import { useI18n } from 'vue-i18n'

// The mark and the name. `short` leaves the name out (the collapsed sidebar); it is then read out instead. The mark is
// the browser icon's own file, so a new logo is one file to replace (docs/brand/README.md).
withDefaults(defineProps<{ short?: boolean; size?: number }>(), { short: false, size: 24 })

const { t } = useI18n()
// Bound, not written in the template: Vite would otherwise try to bundle a file of `public/`.
const icon = '/favicon.svg'
</script>

<template>
  <span
    class="brand-mark"
    :role="short ? 'img' : undefined"
    :aria-label="short ? t('app.name') : undefined"
  >
    <img :src="icon" :width="size" :height="size" alt="" />
    <span v-if="!short">{{ t('app.name') }}</span>
  </span>
</template>

<style scoped>
.brand-mark {
  display: inline-flex;
  align-items: center;
  gap: 8px;
}

img {
  flex-shrink: 0;
}
</style>
