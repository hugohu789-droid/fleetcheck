<script setup lang="ts">
import { useI18n } from 'vue-i18n'

// The wordmark: a dial, as on an odometer, and the name. `short` leaves the name out (the collapsed sidebar); it is
// then read out instead. The dial is drawn as in public/favicon.svg, in the theme's colours.
withDefaults(defineProps<{ short?: boolean; size?: number }>(), { short: false, size: 24 })

const { t } = useI18n()
</script>

<template>
  <span
    class="brand-mark"
    :role="short ? 'img' : undefined"
    :aria-label="short ? t('app.name') : undefined"
  >
    <svg :width="size" :height="size" viewBox="0 0 32 32" aria-hidden="true">
      <rect class="tile" width="32" height="32" rx="7" />
      <path class="line" d="M9.6 22.4a9 9 0 1 1 12.8 0" />
      <path class="line" d="M16 16l4.4-4.4" />
      <circle class="hub" cx="16" cy="16" r="2.2" />
    </svg>
    <span v-if="!short">{{ t('app.name') }}</span>
  </span>
</template>

<style scoped>
.brand-mark {
  display: inline-flex;
  align-items: center;
  gap: 8px;
}

svg {
  flex-shrink: 0;
}

.tile {
  fill: var(--fc-primary);
}

.line {
  fill: none;
  stroke: var(--fc-surface);
  stroke-width: 2.6;
  stroke-linecap: round;
}

.hub {
  fill: var(--fc-surface);
}
</style>
