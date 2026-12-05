<script setup lang="ts">
import { Monitor, Moon, Sun } from 'lucide-vue-next'
import { NButton, NDropdown, NIcon, type DropdownOption } from 'naive-ui'
import { computed, h, type Component } from 'vue'
import { useI18n } from 'vue-i18n'

import { useThemeStore, type ThemePreference } from '@/app/theme'
import { testId } from './testId'

// Header right, 2: Light, Dark or System, set on the store's preference (NFR-2).
const { t } = useI18n()
const theme = useThemeStore()

const themeIcons: Record<ThemePreference, Component> = { light: Sun, dark: Moon, system: Monitor }
const options = computed<DropdownOption[]>(() =>
  (['light', 'dark', 'system'] as const).map((key) => ({
    key,
    label: t(`layout.theme.${key}`),
    icon: () => h(NIcon, null, { default: () => h(themeIcons[key]) }),
    props: testId(`theme-${key}`, { 'aria-current': theme.preference === key }),
  })),
)
function pick(key: string | number) {
  theme.preference = key as ThemePreference
}
</script>

<template>
  <NDropdown trigger="click" :options="options" @select="pick">
    <NButton
      quaternary
      class="theme-button"
      :aria-label="t('layout.theme.label')"
      data-test="theme-menu"
    >
      <template #icon>
        <NIcon><component :is="themeIcons[theme.preference]" /></NIcon>
      </template>
    </NButton>
  </NDropdown>
</template>

<style scoped>
/* At 360 px the header's buttons and tags keep their size; the breadcrumb and the user's name shrink. */
.theme-button {
  flex-shrink: 0;
}
</style>
