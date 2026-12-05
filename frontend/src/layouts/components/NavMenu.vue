<script setup lang="ts">
import { NIcon, NMenu, type MenuOption } from 'naive-ui'
import { computed, h, type Component } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute, useRouter } from 'vue-router'

import { visibleMenu } from '@/app/menu'
import { useAuthStore } from '@/modules/auth'

// The menu, in the sidebar or the drawer. Collapsed to icons, it shows each entry's name in a tooltip.
const props = withDefaults(defineProps<{ collapsed?: boolean }>(), { collapsed: false })
const emit = defineEmits<{ navigate: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()

const icon = (component: Component) => () => h(NIcon, null, { default: () => h(component) })

// SPEC 3.3: only the entries the user's permissions allow, in their groups (app/menu.ts).
const menuOptions = computed<MenuOption[]>(() => {
  const groups = visibleMenu((code) => auth.hasPermission(code)).map((group) => ({
    key: group.key,
    label: t(group.labelKey),
    entries: group.entries.map((entry) => ({
      key: entry.key,
      icon: icon(entry.icon),
      // A real link, so it can be opened in a new tab; a click on the row navigates too (onSelect).
      label: () => h(RouterLink, { to: { name: entry.key } }, { default: () => t(entry.labelKey) }),
    })),
  }))
  // Naive UI shows the collapsed tooltip only for top-level entries, not for entries in a group, and
  // collapsed there is no room for group labels: so collapsed, the entries are top level, with a
  // divider between groups.
  if (props.collapsed) {
    return groups.flatMap((group, i) => [
      ...(i > 0 ? [{ type: 'divider', key: `${group.key}-divider` }] : []),
      ...group.entries,
    ])
  }
  return groups.map((group) => ({
    type: 'group',
    key: group.key,
    label: group.label,
    children: group.entries,
  }))
})
const activeKey = computed(() => String(route.name ?? ''))

// Collapsed, the label link is hidden, so a click on the icon lands on the row, not the link.
async function onSelect(key: string) {
  await router.push({ name: key })
  emit('navigate')
}
</script>

<template>
  <NMenu
    :options="menuOptions"
    :value="activeKey"
    :collapsed="collapsed"
    :collapsed-width="64"
    :collapsed-icon-size="20"
    @update:value="onSelect"
  />
</template>
