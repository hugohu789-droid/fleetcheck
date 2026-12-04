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
import { computed, ref, watchEffect } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterView, useRouter } from 'vue-router'

import { palettes, themeCssVars, themeOverrides, useThemeStore } from '@/app/theme'

const theme = useThemeStore()
// Naive UI's light theme is the default (null); the FleetCheck palette is laid over either one.
const naiveTheme = computed(() => (theme.isDark ? darkTheme : null))
const palette = computed(() => (theme.isDark ? palettes.dark : palettes.light))
const overrides = computed(() => themeOverrides(palette.value, theme.isDark))

// On the document root rather than a wrapper, so teleported drawers and popovers get them too.
// color-scheme makes scrollbars and form controls follow the theme.
watchEffect(() => {
  const root = document.documentElement
  for (const [name, value] of Object.entries(themeCssVars(palette.value))) {
    root.style.setProperty(name, value)
  }
  root.style.colorScheme = theme.isDark ? 'dark' : 'light'
})

// The first page behind sign-in waits for the session restore (app/guard.ts), which can take 20 seconds
// while the demo wakes. Until the first navigation ends, say so instead of showing a blank page.
const { t } = useI18n()
const started = ref(false)
void useRouter()
  .isReady()
  .finally(() => (started.value = true))
</script>

<template>
  <NConfigProvider
    :theme="naiveTheme"
    :theme-overrides="overrides"
    :locale="enUS"
    :date-locale="dateEnUS"
  >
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
