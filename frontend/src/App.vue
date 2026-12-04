<script setup lang="ts">
import {
  darkTheme,
  dateEnUS,
  enUS,
  NConfigProvider,
  NGlobalStyle,
  NMessageProvider,
  NSpin,
} from 'naive-ui'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterView, useRouter } from 'vue-router'

import { useThemeStore } from '@/app/theme'

const theme = useThemeStore()
// Naive UI's light theme is the default (null); colours always come from the active theme.
const naiveTheme = computed(() => (theme.isDark ? darkTheme : null))

// The first page behind sign-in waits for the session restore (app/guard.ts), which can take 20 seconds
// while the demo wakes. Until the first navigation ends, say so instead of showing a blank page.
const { t } = useI18n()
const started = ref(false)
void useRouter()
  .isReady()
  .finally(() => (started.value = true))
</script>

<template>
  <NConfigProvider :theme="naiveTheme" :locale="enUS" :date-locale="dateEnUS">
    <NGlobalStyle />
    <NMessageProvider>
      <RouterView v-if="started" />
      <div v-else class="starting" role="status" data-test="starting">
        <NSpin />
        <p>{{ t('auth.login.wakeUp') }}</p>
      </div>
    </NMessageProvider>
  </NConfigProvider>
</template>

<style scoped>
.starting {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 16px;
  max-width: 440px;
  margin: 20vh auto 0;
  padding: 0 16px;
  text-align: center;
}
</style>
