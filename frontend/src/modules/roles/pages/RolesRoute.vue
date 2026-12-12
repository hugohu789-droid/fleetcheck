<script setup lang="ts">
import { useAuthStore } from '@/modules/auth'

import RolesPage from './RolesPage.vue'
import RoleTemplatesPage from './RoleTemplatesPage.vue'

// The menu's Roles entry: an organisation's own roles (role:read), or the role templates for the Super Admin
// (role_template:manage).
const auth = useAuthStore()
</script>

<template>
  <RolesPage v-if="auth.hasPermission('role:read')" />
  <RoleTemplatesPage v-else />
</template>
