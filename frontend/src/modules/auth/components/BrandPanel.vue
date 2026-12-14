<script setup lang="ts">
import { useI18n } from 'vue-i18n'

import BrandMark from '@/shared/components/BrandMark.vue'

// docs/design-system.md 7.1: the name and three short lines on what it does.
const { t } = useI18n()
const lines = ['rules', 'warnings', 'records'] as const
</script>

<template>
  <section class="brand" data-test="brand-panel">
    <p class="name" data-test="brand-name"><BrandMark :size="28" /></p>
    <ul class="lines">
      <li v-for="line in lines" :key="line" data-test="brand-line">
        {{ t(`auth.brand.${line}`) }}
      </li>
    </ul>
  </section>
</template>

<style scoped>
.brand {
  display: flex;
  flex-direction: column;
  justify-content: center;
  gap: 16px;
  padding: 32px;
  border-radius: 8px;
  background: var(--fc-surface-raised);
}

/* The page-title style of design-system section 3 (20/600); the scale has no larger size. */
.name {
  margin: 0;
  font-size: 20px;
  font-weight: 600;
  color: var(--fc-primary);
}

.lines {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 0;
  padding-left: 20px;
  color: var(--fc-text-secondary);
}
</style>
