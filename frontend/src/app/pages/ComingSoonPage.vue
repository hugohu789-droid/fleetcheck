<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'

import EmptyState from '@/shared/components/EmptyState.vue'
import PageHeader from '@/shared/components/PageHeader.vue'

// A menu entry whose feature is not built yet (app/menu.ts): its name and icon, and when it is planned.
const { t } = useI18n()
const route = useRoute()
const title = computed(() => (route.meta.titleKey ? t(route.meta.titleKey) : ''))
const planned = computed(() => {
  const p = route.meta.planned
  return p
    ? t('pages.comingSoon.planned', {
        release: t(`pages.comingSoon.releases.${p.release}`),
        iteration: p.iteration,
      })
    : undefined
})
</script>

<template>
  <PageHeader :title="title" />
  <EmptyState
    :icon="route.meta.icon"
    :title="t('pages.comingSoon.title')"
    :description="planned ? `${t('pages.comingSoon.body')} ${planned}` : t('pages.comingSoon.body')"
    data-test="coming-soon"
  />
</template>
