<script setup lang="ts">
import { breakpointsTailwind, useBreakpoints } from '@vueuse/core'
import {
  ChevronDown,
  LogOut,
  Menu as MenuIcon,
  Monitor,
  Moon,
  PanelLeftClose,
  PanelLeftOpen,
  Sun,
  User,
} from 'lucide-vue-next'
import {
  NBreadcrumb,
  NBreadcrumbItem,
  NButton,
  NDrawer,
  NDrawerContent,
  NDropdown,
  NIcon,
  NLayout,
  NLayoutContent,
  NLayoutHeader,
  NLayoutSider,
  NMenu,
  NTag,
  useMessage,
  type DropdownOption,
  type MenuOption,
} from 'naive-ui'
import { computed, h, ref, type Component, type HTMLAttributes } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, RouterView, useRoute, useRouter } from 'vue-router'

import { menu, menuGroups, visibleMenu } from '@/app/menu'
import { useThemeStore, type ThemePreference } from '@/app/theme'
import { useAuthStore } from '@/modules/auth'
import { useMock } from '@/shared/config'

const { t, te } = useI18n()
const theme = useThemeStore()
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const message = useMessage()

const icon = (component: Component) => () => h(NIcon, null, { default: () => h(component) })
// Dropdown options take their element's attributes in `props`; Vue's attribute type has no data-*.
const testId = (id: string, extra: HTMLAttributes = {}): HTMLAttributes =>
  ({ 'data-test': id, ...extra }) as HTMLAttributes

// docs/design-system.md 4.2: below lg (1024 px) the sidebar becomes a drawer opened from the header;
// below md (768 px), a phone, the content padding shrinks.
const breakpoints = useBreakpoints(breakpointsTailwind)
const compact = breakpoints.smaller('lg')
const phone = breakpoints.smaller('md')
const drawerOpen = ref(false)
const collapsed = ref(false)

// SPEC 3.3: only the entries the user's permissions allow, in their groups (app/menu.ts).
const menuOptions = computed<MenuOption[]>(() =>
  visibleMenu((code) => auth.hasPermission(code)).map((group) => ({
    type: 'group',
    key: group.key,
    // Collapsed to icons, the sidebar has no room for group labels; the icons keep their tooltips.
    label: () => (collapsed.value && !compact.value ? '' : t(group.labelKey)),
    children: group.entries.map((entry) => ({
      key: entry.key,
      icon: icon(entry.icon),
      label: () => h(RouterLink, { to: { name: entry.key } }, { default: () => t(entry.labelKey) }),
    })),
  })),
)
const activeKey = computed(() => String(route.name ?? ''))

// Organisation users see their organisation; the Super Admin, who belongs to none, sees "Platform".
const context = computed(() =>
  auth.user ? (auth.user.organisationName ?? t('layout.platform')) : '',
)

// Header left: the group, then the page (the profile has no group).
const breadcrumb = computed(() => {
  const entry = menu.find((e) => e.key === route.name)
  const group = entry && menuGroups.find((g) => g.key === entry.group)
  const page = route.meta.titleKey ? t(route.meta.titleKey) : ''
  return group ? [t(group.labelKey), page] : [page]
})

// Header right, 1: one mode badge. Mock mode wins: every mock account is a demo account too.
const modeBadge = computed(() => (useMock ? 'mock' : auth.user?.isDemo ? 'demo' : null))

// Header right, 2: Light, Dark or System, set on the store's preference (NFR-2).
const themeIcons: Record<ThemePreference, Component> = { light: Sun, dark: Moon, system: Monitor }
const themeOptions = computed<DropdownOption[]>(() =>
  (['light', 'dark', 'system'] as const).map((key) => ({
    key,
    label: t(`layout.theme.${key}`),
    icon: icon(themeIcons[key]),
    props: testId(`theme-${key}`, { 'aria-current': theme.preference === key }),
  })),
)
function pickTheme(key: string | number) {
  theme.preference = key as ThemePreference
}

// Header right, 4: name and role, opening Profile and Sign out.
const roleLabel = computed(() => {
  const code = auth.user?.roles[0]
  return code && te(`roles.${code}`) ? t(`roles.${code}`) : ''
})
const userOptions = computed<DropdownOption[]>(() => [
  {
    key: 'profile',
    label: t('menu.profile'),
    icon: icon(User),
    props: testId('profile'),
  },
  {
    key: 'signOut',
    label: t('layout.signOut'),
    icon: icon(LogOut),
    props: testId('sign-out'),
  },
])
const signingOut = ref(false)
async function onUserMenu(key: string | number) {
  if (key === 'profile') {
    await router.push({ name: 'profile' })
    return
  }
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
</script>

<template>
  <NLayout has-sider position="absolute">
    <NLayoutSider
      v-if="!compact"
      bordered
      collapse-mode="width"
      :collapsed="collapsed"
      :width="240"
      :collapsed-width="64"
      content-class="sider"
      data-test="sidebar"
    >
      <div class="brand">
        <span class="name">{{ collapsed ? 'F' : t('app.name') }}</span>
        <NTag v-if="!collapsed && context" size="small" round data-test="context">
          {{ context }}
        </NTag>
      </div>
      <NMenu
        class="menu"
        :options="menuOptions"
        :value="activeKey"
        :collapsed="collapsed"
        :collapsed-width="64"
        :collapsed-icon-size="20"
      />
      <div class="collapse">
        <NButton
          quaternary
          :aria-label="collapsed ? t('layout.expandMenu') : t('layout.collapseMenu')"
          data-test="collapse"
          @click="collapsed = !collapsed"
        >
          <template #icon>
            <NIcon><component :is="collapsed ? PanelLeftOpen : PanelLeftClose" /></NIcon>
          </template>
        </NButton>
      </div>
    </NLayoutSider>
    <NDrawer v-else v-model:show="drawerOpen" placement="left" :width="280">
      <NDrawerContent body-content-class="drawer-body">
        <template #header>
          <div class="brand drawer-brand">
            <span class="name">{{ t('app.name') }}</span>
            <NTag v-if="context" size="small" round data-test="context">{{ context }}</NTag>
          </div>
        </template>
        <NMenu :options="menuOptions" :value="activeKey" @update:value="drawerOpen = false" />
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
        <NTag v-else-if="modeBadge === 'demo'" size="small" class="fixed" data-test="demo-badge">
          {{ t('layout.demo') }}
        </NTag>
        <NDropdown trigger="click" :options="themeOptions" @select="pickTheme">
          <NButton
            quaternary
            class="fixed"
            :aria-label="t('layout.theme.label')"
            data-test="theme-menu"
          >
            <template #icon>
              <NIcon><component :is="themeIcons[theme.preference]" /></NIcon>
            </template>
          </NButton>
        </NDropdown>
        <NDropdown
          v-if="auth.user"
          trigger="click"
          placement="bottom-end"
          :options="userOptions"
          @select="onUserMenu"
        >
          <NButton quaternary class="user-button" :loading="signingOut" data-test="user-menu">
            <span class="user">
              <span class="user-name" :title="auth.user.displayName" data-test="user-name">
                {{ auth.user.displayName }}
              </span>
              <span v-if="!phone && roleLabel" class="user-role caption" data-test="user-role">
                {{ roleLabel }}
              </span>
            </span>
            <NIcon class="chevron"><ChevronDown /></NIcon>
          </NButton>
        </NDropdown>
      </NLayoutHeader>
      <NLayoutContent>
        <main class="content" :class="{ phone }">
          <RouterView />
        </main>
      </NLayoutContent>
    </NLayout>
  </NLayout>
</template>

<style scoped>
:deep(.sider) {
  display: flex;
  flex-direction: column;
  height: 100%;
}

.brand {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 6px;
  padding: 16px 20px 12px;
}

.drawer-brand {
  padding: 0;
}

.name {
  font-size: 18px;
  font-weight: 600;
}

.menu {
  flex: 1;
  overflow-y: auto;
}

.collapse {
  padding: 8px 12px;
  border-top: 1px solid var(--fc-border);
}

.header {
  display: flex;
  align-items: center;
  gap: 8px;
  height: 56px;
  padding: 0 16px;
}

.breadcrumb {
  min-width: 0;
  overflow: hidden;
  white-space: nowrap;
}

.spacer {
  flex: 1;
}

.fixed {
  flex-shrink: 0;
}

/* NFR-1, 360 px: only the user's name shrinks, so the menu button and the header buttons always fit. */
.user-button {
  min-width: 0;
  max-width: 220px;
}

.user {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  min-width: 0;
  line-height: 1.2;
}

.user-name {
  max-width: 100%;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.user-role {
  color: var(--fc-text-secondary);
}

.chevron {
  margin-left: 4px;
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
