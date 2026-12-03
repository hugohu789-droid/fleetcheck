<script setup lang="ts">
import { breakpointsTailwind, useBreakpoints } from '@vueuse/core'
import {
  NButton,
  NDrawer,
  NDrawerContent,
  NLayout,
  NLayoutContent,
  NLayoutHeader,
  NLayoutSider,
  NMenu,
  NSwitch,
  NTag,
  type MenuOption,
} from 'naive-ui'
import { computed, h, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, RouterView, useRoute } from 'vue-router'

import { useThemeStore } from '@/app/theme'
import { useMock } from '@/shared/config'

const { t } = useI18n()
const theme = useThemeStore()
const route = useRoute()

// NFR-1: below the md breakpoint (768 px) the sidebar becomes a drawer opened from the header.
const isMobile = useBreakpoints(breakpointsTailwind).smaller('md')
const drawerOpen = ref(false)

const menuOptions = computed<MenuOption[]>(() => [
  {
    key: 'home',
    label: () => h(RouterLink, { to: { name: 'home' } }, { default: () => t('menu.home') }),
  },
])
const activeKey = computed(() => String(route.name ?? ''))
</script>

<template>
  <NLayout has-sider position="absolute">
    <NLayoutSider v-if="!isMobile" bordered :width="220" data-test="sidebar">
      <div class="brand">{{ t('app.name') }}</div>
      <NMenu :options="menuOptions" :value="activeKey" />
    </NLayoutSider>
    <NDrawer v-else v-model:show="drawerOpen" placement="left" :width="240">
      <NDrawerContent :title="t('app.name')">
        <NMenu :options="menuOptions" :value="activeKey" @update:value="drawerOpen = false" />
      </NDrawerContent>
    </NDrawer>

    <NLayout>
      <NLayoutHeader bordered class="header">
        <NButton
          v-if="isMobile"
          quaternary
          :aria-label="t('layout.openMenu')"
          data-test="open-menu"
          @click="drawerOpen = true"
        >
          ☰
        </NButton>
        <span v-if="isMobile" class="brand-inline">{{ t('app.name') }}</span>
        <span class="spacer" />
        <NTag v-if="useMock" type="warning" size="small" data-test="mock-badge">
          {{ t('layout.mockData') }}
        </NTag>
        <NSwitch
          :value="theme.isDark"
          :aria-label="t('layout.darkMode')"
          data-test="theme-switch"
          @update:value="theme.setDark"
        >
          <template #checked>{{ t('layout.dark') }}</template>
          <template #unchecked>{{ t('layout.light') }}</template>
        </NSwitch>
      </NLayoutHeader>
      <NLayoutContent content-style="padding: 16px;">
        <RouterView />
      </NLayoutContent>
    </NLayout>
  </NLayout>
</template>

<style scoped>
.brand {
  padding: 16px 20px;
  font-size: 18px;
  font-weight: 600;
}

.brand-inline {
  font-weight: 600;
}

.header {
  display: flex;
  align-items: center;
  gap: 8px;
  height: 56px;
  padding: 0 16px;
}

.spacer {
  flex: 1;
}
</style>
