<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'

import { useAuthStore } from '@/modules/auth'

import RoleEditor from '../components/RoleEditor.vue'

// One role or template, or a new role (`/roles/new`, with `?from=` for a copy). The key gives each its own editor,
// so nothing typed for one is left over in the next.
const route = useRoute()
const auth = useAuthStore()
const roleId = computed(() => String(route.params.roleId))
const from = computed(() => (typeof route.query.from === 'string' ? route.query.from : undefined))
</script>

<template>
  <RoleEditor
    :key="`${roleId} ${from}`"
    :role-id="roleId"
    :copy-of="from"
    :templates="auth.hasPermission('role_template:manage')"
  />
</template>
