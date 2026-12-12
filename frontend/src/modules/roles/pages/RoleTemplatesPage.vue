<script setup lang="ts">
import { ShieldCheck } from 'lucide-vue-next'
import { NAlert } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'

import { listTemplates } from '../api/roles'
import RoleRows from '../components/RoleRows.vue'
import { useLoad } from '@/shared/composables/useLoad'

// The role templates, for the Super Admin (specs/roles-and-permissions.md, 3.4).
const { t } = useI18n()
const { data, loading, failed, reload } = useLoad(listTemplates)
void reload()
const permissionCount = (id: string) => data.value?.find((r) => r.id === id)?.permissions.length
</script>

<template>
  <section>
    <PageHeader :title="t('roles.templates.title')" :subtitle="t('roles.templates.subtitle')" />
    <NAlert type="info" class="note" data-test="templates-note">
      {{ t('roles.templates.note') }}
    </NAlert>
    <PageState
      :loading="loading"
      :failed="failed"
      :empty="data?.length === 0"
      :empty-title="t('roles.empty')"
      :empty-icon="ShieldCheck"
      @retry="reload"
    >
      <RoleRows v-if="data" :rows="data">
        <template #side="{ id }">
          {{ t('roles.permissionCount', permissionCount(id) ?? 0) }}
        </template>
      </RoleRows>
    </PageState>
  </section>
</template>

<style scoped>
.note {
  margin-bottom: 16px;
}
</style>
