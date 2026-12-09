<script setup lang="ts">
import { NAlert } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import { isLiveMocked } from '@/mocks/live/endpoints'

/**
 * SPEC 6.3: a page that uses any call MSW answers on the live site says so. `endpoints` are the calls the
 * page makes, as "METHOD /path"; the banner shows while any of them is on the live mock list.
 */
const props = defineProps<{ endpoints: string[] }>()
const { t } = useI18n()

const shown = computed(() => props.endpoints.some((e) => isLiveMocked(e)))
</script>

<template>
  <NAlert
    v-if="shown"
    type="warning"
    :title="t('common.sampleData.title')"
    class="sample-data"
    data-test="sample-data-banner"
  >
    {{ t('common.sampleData.body') }}
  </NAlert>
</template>

<style scoped>
.sample-data {
  margin-bottom: 16px;
}
</style>
