<script setup lang="ts">
import { NCheckbox } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import { lockReason, setPermissions } from '../permissions'
import type { PermissionFunction, PermissionMenu, VehicleScope } from '../types'

// The permissions of a role, as checkboxes under their menu (specs/roles-and-permissions.md, 3.5). A menu's own
// checkbox ticks or unticks all its functions that can be changed.
const props = defineProps<{
  menus: PermissionMenu[]
  isAdminRole: boolean
  vehicleScope: VehicleScope
  readonly: boolean
}>()
const codes = defineModel<string[]>({ required: true })

const { t } = useI18n()
const reason = (fn: PermissionFunction) =>
  lockReason(fn, props.isAdminRole, props.vehicleScope, props.menus)
const changeable = (menu: PermissionMenu) => menu.functions.filter((f) => reason(f) === null)
const ticked = (fn: PermissionFunction) => codes.value.includes(fn.code)
const all = (menu: PermissionMenu) => {
  const functions = changeable(menu).length > 0 ? changeable(menu) : menu.functions
  return functions.every(ticked)
}

function set(functions: PermissionFunction[], on: boolean) {
  codes.value = setPermissions(codes.value, functions, on, props.menus)
}

function note(fn: PermissionFunction): string | null {
  const why = reason(fn)
  if (why) return t(`roles.editor.${why}`)
  // specs/vehicles.md, "Drivers and assignments": which vehicles it covers depends on another permission.
  return fn.code === 'vehicle_record:write' ? t('roles.editor.recordsOnAssigned') : null
}
</script>

<template>
  <div class="menus" data-test="permission-tree">
    <div
      v-for="menu in menus"
      :key="menu.key"
      role="group"
      :aria-label="t(`menu.${menu.key}`)"
      class="menu"
    >
      <NCheckbox
        :checked="all(menu)"
        :indeterminate="!all(menu) && menu.functions.some(ticked)"
        :disabled="readonly || changeable(menu).length === 0"
        :data-test="`menu-${menu.key}`"
        @update:checked="(on: boolean) => set(changeable(menu), on)"
      >
        <strong>{{ t(`menu.${menu.key}`) }}</strong>
      </NCheckbox>
      <div v-for="fn in menu.functions" :key="fn.code" class="function">
        <NCheckbox
          :checked="ticked(fn)"
          :disabled="readonly || reason(fn) !== null"
          :data-test="`permission-${fn.code}`"
          @update:checked="(on: boolean) => set([fn], on)"
        >
          {{ fn.name }}
        </NCheckbox>
        <p v-if="note(fn)" class="note caption">{{ note(fn) }}</p>
      </div>
    </div>
  </div>
</template>

<style scoped>
.menus {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(300px, 100%), 1fr));
  gap: 12px;
  width: 100%;
}

.menu {
  min-width: 0;
  padding: 12px 16px;
  border: 1px solid var(--fc-border);
  border-radius: 8px;
}

.function {
  margin: 8px 0 0 24px;
}

.note {
  margin: 2px 0 0 24px;
  color: var(--fc-text-secondary);
}
</style>
