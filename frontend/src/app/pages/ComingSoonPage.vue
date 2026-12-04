<script setup lang="ts">
import { NEmpty } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'

// A menu entry whose feature is not built yet (app/menu.ts): its title and a short note.
const { t } = useI18n()
const route = useRoute()
const title = computed(() => (route.meta.titleKey ? t(route.meta.titleKey) : ''))
</script>

<template>
  <section>
    <h1 data-test="page-title">{{ title }}</h1>
    <NEmpty :description="t('pages.comingSoon.body')" data-test="coming-soon">
      <template #extra>{{ t('pages.comingSoon.title') }}</template>
    </NEmpty>
  </section>
</template>
