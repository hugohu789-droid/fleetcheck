<script setup lang="ts">
import { Plus } from 'lucide-vue-next'
import { NButton, NCard, NIcon } from 'naive-ui'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'

import { organisationUsers } from '../api/users'

import UserList from './UserList.vue'

// One organisation's users on its page, for the Super Admin (specs/users.md, task 3): add an Org Admin, reset a
// password, disable and enable. The page needs `tenant:manage`, the permission of these endpoints. The organisation
// is read once: the page gives the card a key, so another organisation is another card.
const props = defineProps<{ organisationId: string }>()
const { t } = useI18n()
const source = organisationUsers(props.organisationId)
const list = ref<InstanceType<typeof UserList> | null>(null)
</script>

<template>
  <NCard :title="t('users.title')" size="small" data-test="organisation-users">
    <template #header-extra>
      <NButton size="small" data-test="add-admin" @click="list?.add()">
        <template #icon>
          <NIcon aria-hidden="true"><Plus /></NIcon>
        </template>
        {{ t('users.form.addAdmin') }}
      </NButton>
    </template>
    <UserList ref="list" :source="source" can-write admins-only />
  </NCard>
</template>
