<script setup lang="ts">
import { NButton, NResult } from 'naive-ui'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

const { t } = useI18n()
</script>

<template>
  <NResult
    class="error-page"
    status="404"
    :title="t('pages.notFound.title')"
    :description="t('pages.notFound.body')"
    data-test="not-found"
  >
    <template #footer>
      <RouterLink v-slot="{ navigate }" :to="{ name: 'dashboard' }" custom>
        <NButton type="primary" @click="navigate">{{ t('pages.backToDashboard') }}</NButton>
      </RouterLink>
    </template>
  </NResult>
</template>

<style scoped>
.error-page {
  margin: auto;
}
</style>
