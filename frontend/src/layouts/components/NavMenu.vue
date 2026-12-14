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

const link = (key: string, attrs: Record<string, string>, content: () => unknown) =>
  h(RouterLink, { to: { name: key }, ...attrs }, { default: content })
const icon = (component: Component) => h(NIcon, null, { default: () => h(component) })

// SPEC 3.3: only the entries the user's permissions allow, in their groups (app/menu.ts).
// Each entry has one real link, so it can be opened in a new tab and reached with the keyboard: the
// label, or collapsed, when Naive UI hides the label, the icon, named by aria-label. A hidden link
// would be a tab stop with nothing to see.
const menuOptions = computed<MenuOption[]>(() => {
  const groups = visibleMenu((code) => auth.hasPermission(code)).map((group) => ({
    key: group.key,
    label: t(group.labelKey),
    entries: group.entries.map((entry) => {
      const name = () => t(entry.labelKey)
      // A page that is not built yet says so before it is opened (app/menu.ts, component).
      const extra = entry.component ? undefined : () => t('layout.planned')
      return props.collapsed
        ? {
            key: entry.key,
            icon: () => link(entry.key, { 'aria-label': name() }, () => icon(entry.icon)),
            label: name,
          }
        : {
            key: entry.key,
            icon: () => icon(entry.icon),
            label: () => link(entry.key, {}, name),
            extra,
          }
    }),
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
// A page under an entry (app/menu.ts, subPages) marks that entry.
const activeKey = computed(() => String(route.meta.menuKey ?? route.name ?? ''))

// A click anywhere on the row navigates, not only on the link. Ctrl, Cmd or Shift with the click means
// a new tab or window, which the browser opens from the link: this tab stays where it is. Naive UI
// reports the row click without its event, so the keys are read first, as the click goes down.
let newTab = false
function onClickCapture(event: MouseEvent) {
  newTab = event.ctrlKey || event.metaKey || event.shiftKey
}
async function onSelect(key: string) {
  if (newTab) return
  await router.push({ name: key })
  emit('navigate')
}
</script>

<template>
  <NMenu
    class="nav"
    :options="menuOptions"
    :value="activeKey"
    :collapsed="collapsed"
    :collapsed-width="64"
    :collapsed-icon-size="20"
    :indent="16"
    @click.capture="onClickCapture"
    @update:value="onSelect"
  />
</template>

<style scoped>
/* Room for the longest name with "Planned" beside it. */
.nav:not(.n-menu--collapsed) :deep(.n-menu-item-content) {
  padding-right: 8px;
}

.nav :deep(.n-menu-item-content-header__extra) {
  font-size: 11px;
}

/* Naive UI removes the outline from links in the menu; the keyboard needs to see where it is (NFR-4). */
/* Collapsed, the icon is the link: it keeps the icon's colour (active, hover) and size, not a link's. */
.nav :deep(.n-menu-item-content__icon a) {
  display: inline-flex;
  color: inherit;
}

.nav :deep(a:focus-visible) {
  outline: 2px solid var(--fc-primary);
  outline-offset: 2px;
  border-radius: 2px;
}
</style>
