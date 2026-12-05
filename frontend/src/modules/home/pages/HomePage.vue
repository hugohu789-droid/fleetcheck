<script setup lang="ts">
import { NAlert, NCard, NDescriptions, NDescriptionsItem, NSpin, NTag } from 'naive-ui'
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'

import PageHeader from '@/shared/components/PageHeader.vue'

import { getHealth, type Health } from '../api/health'

const { t } = useI18n()

const health = ref<Health | null>(null)
const loading = ref(true)
const failed = ref(false)

onMounted(async () => {
  try {
    health.value = await getHealth()
  } catch {
    failed.value = true
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <section>
    <PageHeader :title="t('home.title')" :subtitle="t('home.intro')" />

    <NCard :title="t('home.health.title')" class="health-card">
      <NSpin v-if="loading" size="small" />
      <NAlert
        v-else-if="failed"
        type="error"
        :title="t('home.health.unreachable')"
        data-test="health-error"
      />
      <NDescriptions v-else-if="health" :column="1" label-placement="left">
        <NDescriptionsItem :label="t('home.health.api')">
          <NTag
            :type="health.status === 'ok' ? 'success' : 'warning'"
            size="small"
            data-test="health-status"
          >
            {{ health.status === 'ok' ? t('home.health.ok') : t('home.health.degraded') }}
          </NTag>
        </NDescriptionsItem>
        <NDescriptionsItem :label="t('home.health.database')">
          <NTag
            :type="health.database === 'up' ? 'success' : 'error'"
            size="small"
            data-test="health-database"
          >
            {{ health.database === 'up' ? t('home.health.up') : t('home.health.down') }}
          </NTag>
        </NDescriptionsItem>
        <NDescriptionsItem :label="t('home.health.version')">
          <span data-test="health-version">{{ health.version }}</span>
        </NDescriptionsItem>
      </NDescriptions>
    </NCard>
  </section>
</template>

<style scoped>
.health-card {
  max-width: 480px;
}
</style>
