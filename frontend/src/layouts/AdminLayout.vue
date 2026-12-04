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
  useMessage,
  type MenuOption,
} from 'naive-ui'
import { computed, h, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, RouterView, useRoute, useRouter } from 'vue-router'

import { useThemeStore } from '@/app/theme'
import { useAuthStore } from '@/modules/auth'
import { useMock } from '@/shared/config'

const { t } = useI18n()
const theme = useThemeStore()
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const message = useMessage()

const signingOut = ref(false)
async function signOut() {
  signingOut.value = true
  try {
    await auth.logout()
  } catch {
    // Still signed in at the server (auth store, logout): say so, so the user can try again.
    message.error(t('layout.signOutFailed'))
    return
  } finally {
    signingOut.value = false
  }
  await router.push({ name: 'login' })
}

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
        <!-- NFR-1, 360 px: on a phone the signed-in user's name takes the brand's place (the brand is in
             the drawer), and only the name shrinks, so the buttons and the switch always fit. -->
        <span v-if="isMobile && !auth.user" class="brand-inline">{{ t('app.name') }}</span>
        <span v-if="auth.user" class="user" :title="auth.user.displayName" data-test="user-name">{{
          auth.user.displayName
        }}</span>
        <span class="spacer" />
        <NTag v-if="useMock" type="warning" size="small" class="fixed" data-test="mock-badge">
          {{ t('layout.mockData') }}
        </NTag>
        <template v-if="auth.user">
          <NButton
            size="small"
            class="fixed"
            :loading="signingOut"
            data-test="sign-out"
            @click="signOut"
          >
            {{ t('layout.signOut') }}
          </NButton>
        </template>
        <NButton
          v-else
          size="small"
          class="fixed"
          data-test="sign-in-link"
          @click="router.push({ name: 'login' })"
        >
          {{ t('layout.signIn') }}
        </NButton>
        <NSwitch
          class="fixed"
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

.fixed {
  flex-shrink: 0;
}

.user {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
</style>
