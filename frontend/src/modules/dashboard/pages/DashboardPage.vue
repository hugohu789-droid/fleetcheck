<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import { HomePage } from '@/modules/home'
import PageHeader from '@/shared/components/PageHeader.vue'

import OrganisationDashboard from '../components/OrganisationDashboard.vue'

const { t } = useI18n()
const auth = useAuthStore()

// An organisation user gets the organisation dashboard (specs/dashboard.md, Demo v1). A platform user belongs to no
// organisation (the API answers 403); their platform dashboard comes after Demo v1, so they keep the system status.
const inOrganisation = computed(() => Boolean(auth.user?.organisationName))
</script>

<template>
  <section v-if="inOrganisation">
    <PageHeader :title="t('dashboard.title')" :subtitle="auth.user?.organisationName ?? ''" />
    <OrganisationDashboard />
  </section>
  <HomePage v-else />
</template>
