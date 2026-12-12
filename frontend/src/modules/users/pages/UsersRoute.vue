<script setup lang="ts">
import ComingSoonPage from '@/app/pages/ComingSoonPage.vue'
import { useAuthStore } from '@/modules/auth'

import UsersPage from './UsersPage.vue'

// The menu's Users entry serves both the Org Admin (user:read) and the Super Admin (platform_user:manage), as
// SPEC 3.3 places it. The organisation's users are built (specs/users.md); the Super Admin's platform users are
// not yet, so the Super Admin sees the coming-soon page rather than an organisation list they cannot read.
const auth = useAuthStore()
</script>

<template>
  <UsersPage v-if="auth.hasPermission('user:read')" />
  <ComingSoonPage v-else />
</template>
