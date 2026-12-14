<script setup lang="ts">
import { breakpointsTailwind, useBreakpoints } from '@vueuse/core'
import { Menu as MenuIcon } from 'lucide-vue-next'
import {
  NBreadcrumb,
  NBreadcrumbItem,
  NButton,
  NDrawer,
  NDrawerContent,
  NIcon,
  NLayout,
  NLayoutContent,
  NLayoutHeader,
  NTag,
} from 'naive-ui'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterView, useRoute } from 'vue-router'

import { menu, menuGroups } from '@/app/menu'
import { useAuthStore } from '@/modules/auth'
import BrandMark from '@/shared/components/BrandMark.vue'
import DemoBanner from '@/shared/components/DemoBanner.vue'
import { useMock } from '@/shared/config'
import AppSidebar from './components/AppSidebar.vue'
import NavMenu from './components/NavMenu.vue'
import ThemeMenu from './components/ThemeMenu.vue'
import UserMenu from './components/UserMenu.vue'

const { t } = useI18n()
const auth = useAuthStore()
const route = useRoute()

// docs/design-system.md 4.2: below lg (1024 px) the sidebar becomes a drawer opened from the header;
// below md (768 px), a phone, the content padding shrinks.
const breakpoints = useBreakpoints(breakpointsTailwind)
const compact = breakpoints.smaller('lg')
const phone = breakpoints.smaller('md')
const drawerOpen = ref(false)
const collapsed = ref(false)

// Organisation users see their organisation; the Super Admin, who belongs to none, sees "Platform".
const context = computed(() =>
  auth.user ? (auth.user.organisationName ?? t('layout.platform')) : '',
)

// Header left: the group, then the page (the profile has no group); a page under an entry
// (app/menu.ts, subPages) has the entry between them.
const breadcrumb = computed(() => {
  const entry = menu.find((e) => e.key === (route.meta.menuKey ?? route.name))
  const group = entry && menuGroups.find((g) => g.key === entry.group)
  const page = route.meta.titleKey ? t(route.meta.titleKey) : ''
  const parent = route.meta.menuKey && entry ? [t(entry.labelKey)] : []
  return group ? [t(group.labelKey), ...parent, page] : [page]
})

// Header right, 1: one mode badge. Mock mode wins: every mock account is a demo account too.
const modeBadge = computed(() => (useMock ? 'mock' : auth.user?.isDemo ? 'demo' : null))
</script>

<template>
  <div class="shell">
    <DemoBanner v-if="auth.user?.demoMode" />
    <div class="body">
      <NLayout has-sider position="absolute">
        <AppSidebar v-if="!compact" v-model:collapsed="collapsed" :context="context" />
        <NDrawer v-else v-model:show="drawerOpen" placement="left" :width="280">
          <NDrawerContent>
            <template #header>
              <div class="drawer-brand">
                <span class="name"><BrandMark /></span>
                <NTag v-if="context" size="small" round data-test="context">{{ context }}</NTag>
              </div>
            </template>
            <NavMenu @navigate="drawerOpen = false" />
          </NDrawerContent>
        </NDrawer>

        <NLayout :native-scrollbar="true">
          <NLayoutHeader bordered class="header" data-test="header">
            <NButton
              v-if="compact"
              quaternary
              class="fixed"
              :aria-label="t('layout.openMenu')"
              data-test="open-menu"
              @click="drawerOpen = true"
            >
              <template #icon>
                <NIcon><MenuIcon /></NIcon>
              </template>
            </NButton>
            <NBreadcrumb class="breadcrumb" data-test="breadcrumb">
              <NBreadcrumbItem v-for="(item, i) in breadcrumb" :key="i" :clickable="false">
                {{ item }}
              </NBreadcrumbItem>
            </NBreadcrumb>
            <span class="spacer" />
            <NTag
              v-if="modeBadge === 'mock'"
              type="warning"
              size="small"
              class="fixed"
              data-test="mock-badge"
            >
              {{ t('layout.mockData') }}
            </NTag>
            <NTag
              v-else-if="modeBadge === 'demo'"
              size="small"
              class="fixed"
              data-test="demo-badge"
            >
              {{ t('layout.demo') }}
            </NTag>
            <ThemeMenu />
            <UserMenu :show-role="!phone" />
          </NLayoutHeader>
          <NLayoutContent>
            <main class="content" :class="{ phone }">
              <RouterView />
            </main>
          </NLayoutContent>
        </NLayout>
      </NLayout>
    </div>
  </div>
</template>

<style scoped>
/* The demo banner above, always in view; the page scrolls in the rest. */
.shell {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
}

.body {
  position: relative;
  flex: 1;
  min-height: 0;
}

.drawer-brand {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 6px;
}

.name {
  font-size: 18px;
  font-weight: 600;
}

.header {
  display: flex;
  align-items: center;
  gap: 8px;
  height: 56px;
  padding: 0 16px;
}

/* When the header is short of room the breadcrumb gives way first, before the user's name (UserMenu). */
.breadcrumb {
  flex-shrink: 100;
  min-width: 0;
  overflow: hidden;
  white-space: nowrap;
}

/* Its items shrink inside it, so a long breadcrumb (a page under an entry has three crumbs) stays
   within the header instead of running past the window, clipped, at 360 px. */
.breadcrumb :deep(ul) {
  display: flex;
  min-width: 0;
}

.breadcrumb :deep(li) {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
}

/* On a phone there is no room for it, and the page's title is right below. */
@media (max-width: 767px) {
  .breadcrumb {
    display: none;
  }
}

.spacer {
  flex: 1;
}

.fixed {
  flex-shrink: 0;
}

.content {
  max-width: 1440px;
  margin: 0 auto;
  padding: 24px;
}

.content.phone {
  padding: 12px;
}
</style>
