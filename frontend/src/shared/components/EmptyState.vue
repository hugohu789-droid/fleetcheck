<script setup lang="ts">
import { NIcon } from 'naive-ui'
import type { Component } from 'vue'

// Nothing to show yet (docs/design-system.md, section 6): an icon, a title, a short description and
// optional actions below.
defineProps<{ icon?: Component; title: string; description?: string }>()
</script>

<template>
  <section class="empty-state" data-test="empty-state">
    <NIcon v-if="icon" class="icon" :size="40" aria-hidden="true">
      <component :is="icon" />
    </NIcon>
    <h2 class="title" data-test="empty-title">{{ title }}</h2>
    <p v-if="description" class="description" data-test="empty-description">{{ description }}</p>
    <div v-if="$slots.default" class="actions"><slot /></div>
  </section>
</template>

<style scoped>
.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 8px;
  padding: 48px 16px;
  text-align: center;
  background: var(--fc-surface);
  border: 1px solid var(--fc-border);
  border-radius: 8px;
}

.icon {
  color: var(--fc-primary);
}

.title {
  margin: 8px 0 0;
  font-size: 15px;
  font-weight: 600;
}

.description {
  max-width: 480px;
  margin: 0;
  color: var(--fc-text-secondary);
}

.actions {
  margin-top: 8px;
}
</style>
