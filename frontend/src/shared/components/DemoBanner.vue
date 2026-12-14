<script setup lang="ts">
import { useI18n } from 'vue-i18n'

// specs/demo-data.md, "Limits of the public demo": on every page of a shared demo, before and after sign-in. It stays in
// view while the page scrolls, and cannot be closed. `detail` adds what that means, where there is room for it.
defineProps<{ detail?: boolean }>()
const { t } = useI18n()
</script>

<template>
  <p class="demo-banner" role="note" data-test="demo-banner">
    <strong>{{ t('demoBanner.text') }}</strong>
    <span v-if="detail" class="detail">{{ t('demoBanner.detail') }}</span>
  </p>
</template>

<style scoped>
.demo-banner {
  flex-shrink: 0;
  margin: 0;
  padding: 6px 16px;
  background: var(--fc-warning-bg);
  color: var(--fc-warning);
  font-size: 13px;
  line-height: 1.4;
  text-align: center;
}

/* The template compiler drops a space between the two. */
.detail {
  margin-left: 0.4em;
}
</style>
