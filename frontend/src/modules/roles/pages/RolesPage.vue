<script setup lang="ts">
import { Plus, ShieldCheck } from 'lucide-vue-next'
import { NButton, NIcon, NTag } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'

import { listRoles } from '../api/roles'
import RoleRows from '../components/RoleRows.vue'
import { useLoad } from '@/shared/composables/useLoad'
import { newRoleId } from '../types'

// The organisation's roles (specs/roles-and-permissions.md, 3.5).
const { t } = useI18n()
const router = useRouter()
const auth = useAuthStore()
const canWrite = computed(() => auth.hasPermission('role:write'))
const { data, loading, failed, reload } = useLoad(listRoles)
void reload()
const role = (id: string) => data.value!.find((r) => r.id === id)! // Only called for the rows shown.

// A copy opens as a new role, filled from the other one; nothing is stored until it is saved.
const add = (from?: string) =>
  router.push({ name: 'role', params: { roleId: newRoleId }, query: from ? { from } : {} })
</script>

<template>
  <section>
    <PageHeader :title="t('roles.title')" :subtitle="t('roles.subtitle')">
      <template v-if="canWrite" #actions>
        <NButton type="primary" data-test="add-role" @click="add()">
          <template #icon>
            <NIcon aria-hidden="true"><Plus /></NIcon>
          </template>
          {{ t('roles.add') }}
        </NButton>
      </template>
    </PageHeader>
    <PageState
      :loading="loading"
      :failed="failed"
      :empty="data?.length === 0"
      :empty-title="t('roles.empty')"
      :empty-icon="ShieldCheck"
      @retry="reload"
    >
      <RoleRows v-if="data" :rows="data">
        <template #tags="{ id }">
          <NTag v-if="role(id).templateCode" size="small">{{ t('roles.builtIn') }}</NTag>
          <NTag v-if="role(id).vehicleScope === 'assigned'" size="small">
            {{ t('roles.assignedOnly') }}
          </NTag>
          <StatusTag
            :label="t(`roles.statuses.${role(id).status}`)"
            :type="role(id).status === 'active' ? 'success' : 'default'"
          />
        </template>
        <template #side="{ id }">
          <span>{{ t('roles.activeUsers', Number(role(id).activeUserCount)) }}</span>
          <NButton
            v-if="canWrite"
            size="small"
            quaternary
            :aria-label="t('roles.copyOf', { name: role(id).name })"
            :data-test="`copy-${role(id).code}`"
            @click="add(id)"
          >
            {{ t('roles.copy') }}
          </NButton>
        </template>
      </RoleRows>
    </PageState>
  </section>
</template>
