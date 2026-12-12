<script setup lang="ts">
import { RouterLink } from 'vue-router'

// The rows of roles or of templates: each name opens its editor. One layout for a desktop and a phone, as a list this
// short needs no table. The slots hold the tags, the details and the buttons of a row.
defineProps<{ rows: { id: string; name: string }[] }>()
</script>

<template>
  <ul class="rows" data-test="role-rows">
    <li v-for="row in rows" :key="row.id" class="row" data-test="role-row">
      <div class="main">
        <RouterLink :to="{ name: 'role', params: { roleId: row.id } }" class="name">
          {{ row.name }}
        </RouterLink>
        <slot :id="row.id" name="tags" />
      </div>
      <div class="side">
        <slot :id="row.id" name="side" />
      </div>
    </li>
  </ul>
</template>

<style scoped>
.rows {
  padding: 0;
  margin: 0;
  list-style: none;
  background: var(--fc-surface);
  border: 1px solid var(--fc-border);
  border-radius: 8px;
}

.row {
  display: flex;
  flex-wrap: wrap;
  gap: 8px 16px;
  align-items: center;
  justify-content: space-between;
  padding: 12px 16px;
}

.row + .row {
  border-top: 1px solid var(--fc-border);
}

.main,
.side {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  align-items: center;
  min-width: 0;
}

.side {
  color: var(--fc-text-secondary);
}

.name {
  font-weight: 600;
  color: var(--fc-primary);
  overflow-wrap: anywhere;
}
</style>
