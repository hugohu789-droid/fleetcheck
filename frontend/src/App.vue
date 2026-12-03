<script setup lang="ts">
import {
  darkTheme,
  dateEnUS,
  enUS,
  NConfigProvider,
  NGlobalStyle,
  NMessageProvider,
} from 'naive-ui'
import { computed } from 'vue'
import { RouterView } from 'vue-router'

import { useThemeStore } from '@/app/theme'

const theme = useThemeStore()
// Naive UI's light theme is the default (null); colours always come from the active theme.
const naiveTheme = computed(() => (theme.isDark ? darkTheme : null))
</script>

<template>
  <NConfigProvider :theme="naiveTheme" :locale="enUS" :date-locale="dateEnUS">
    <NGlobalStyle />
    <NMessageProvider>
      <RouterView />
    </NMessageProvider>
  </NConfigProvider>
</template>
