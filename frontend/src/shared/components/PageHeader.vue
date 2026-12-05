<script setup lang="ts">
// The top of a page (docs/design-system.md, section 6): its title, an optional subtitle, and actions
// on the right. The breadcrumb is in the layout's header, not here.
defineProps<{ title: string; subtitle?: string }>()
</script>

<template>
  <header class="page-header">
    <div class="text">
      <h1 data-test="page-title">{{ title }}</h1>
      <p v-if="subtitle" class="subtitle" data-test="page-subtitle">{{ subtitle }}</p>
    </div>
    <div v-if="$slots.actions" class="actions" data-test="page-actions">
      <slot name="actions" />
    </div>
  </header>
</template>

<style scoped>
.page-header {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 20px;
}

h1 {
  margin: 0;
}

.subtitle {
  margin: 4px 0 0;
  color: var(--fc-text-secondary);
}

.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}
</style>
