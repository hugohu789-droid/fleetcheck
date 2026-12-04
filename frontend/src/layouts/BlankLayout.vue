<script setup lang="ts">
import { NLayout, NTag } from 'naive-ui'
import { useI18n } from 'vue-i18n'
import { RouterView } from 'vue-router'

import { useMock } from '@/shared/config'

const { t } = useI18n()
</script>

<template>
  <!-- Pages without the menu (login, errors). The page centres itself with margin: auto, which,
       unlike align-items: center, scrolls instead of cutting off the top when it is taller than the screen. -->
  <NLayout position="absolute" content-style="display: flex; min-height: 100%; padding: 16px;">
    <RouterView />
    <!-- SPEC 6.3: the badge shows on every screen in mock mode, the login page included. -->
    <NTag v-if="useMock" type="warning" size="small" class="mock-badge" data-test="mock-badge">
      {{ t('layout.mockData') }}
    </NTag>
  </NLayout>
</template>

<style scoped>
.mock-badge {
  position: fixed;
  top: 8px;
  right: 8px;
}
</style>
