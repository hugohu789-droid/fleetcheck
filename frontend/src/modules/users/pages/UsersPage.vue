<script setup lang="ts">
import { Plus } from 'lucide-vue-next'
import { NButton, NIcon } from 'naive-ui'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import PageHeader from '@/shared/components/PageHeader.vue'

import { ownUsers } from '../api/users'
import UserList from '../components/UserList.vue'

// The Org Admin's users (FR-U1 to FR-U3).
const { t } = useI18n()
const auth = useAuthStore()
const canWrite = computed(() => auth.hasPermission('user:write'))
const list = ref<InstanceType<typeof UserList> | null>(null)
</script>

<template>
  <section>
    <PageHeader :title="t('users.title')" :subtitle="t('users.subtitle')">
      <template v-if="canWrite" #actions>
        <NButton type="primary" data-test="add-user" @click="list?.add()">
          <template #icon>
            <NIcon aria-hidden="true"><Plus /></NIcon>
          </template>
          {{ t('users.add') }}
        </NButton>
      </template>
    </PageHeader>
    <UserList ref="list" :source="ownUsers" :can-write="canWrite" />
  </section>
</template>
