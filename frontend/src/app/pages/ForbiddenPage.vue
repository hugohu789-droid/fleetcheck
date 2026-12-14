<script setup lang="ts">
import { NButton, NResult } from 'naive-ui'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import DemoBanner from '@/shared/components/DemoBanner.vue'

const { t } = useI18n()
const auth = useAuthStore()
</script>

<template>
  <div class="error-page">
    <DemoBanner v-if="auth.user?.demoMode" />
    <NResult
      class="result"
      status="403"
      :title="t('pages.forbidden.title')"
      :description="t('pages.forbidden.body')"
      data-test="forbidden"
    >
      <template #footer>
        <RouterLink v-slot="{ navigate }" :to="{ name: 'dashboard' }" custom>
          <NButton type="primary" @click="navigate">{{ t('pages.backToDashboard') }}</NButton>
        </RouterLink>
      </template>
    </NResult>
  </div>
</template>

<style scoped>
.error-page {
  display: flex;
  flex: 1;
  flex-direction: column;
  min-width: 0;
}

.result {
  margin: auto;
}
</style>
