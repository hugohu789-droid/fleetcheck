<script setup lang="ts">
import { PanelLeftClose, PanelLeftOpen } from 'lucide-vue-next'
import { NButton, NIcon, NLayoutSider, NTag } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import NavMenu from './NavMenu.vue'

// docs/design-system.md 4.1: 240 px, collapsible to 64 px (icons only, names in tooltips).
defineProps<{ context: string }>()
const collapsed = defineModel<boolean>('collapsed', { required: true })

const { t } = useI18n()
// Collapsed, only the app name's first letter fits.
const brand = computed(() => (collapsed.value ? t('app.name').charAt(0) : t('app.name')))
</script>

<template>
  <NLayoutSider
    bordered
    collapse-mode="width"
    :collapsed="collapsed"
    :width="240"
    :collapsed-width="64"
    content-class="sider"
    data-test="sidebar"
  >
    <div class="brand">
      <span class="name" data-test="brand">{{ brand }}</span>
      <NTag v-if="!collapsed && context" size="small" round data-test="context">
        {{ context }}
      </NTag>
    </div>
    <NavMenu class="menu" :collapsed="collapsed" />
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
</style>
