<script setup lang="ts">
import { NAlert, NButton, NCard, useMessage } from 'naive-ui'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { MyLicenceCard } from '@/modules/drivers'
import PageHeader from '@/shared/components/PageHeader.vue'

import ChangePasswordDrawer from '../components/ChangePasswordDrawer.vue'

// The profile (SPEC 3.3, FR-A3): the signed-in account, and changing its password. A shared account
// (FR-A4, `isDemo` until the user management task renames it `isShared`) cannot change its password,
// so it is not offered one; the API refuses it anyway (403).
const { t } = useI18n()
const auth = useAuthStore()
const message = useMessage()
const router = useRouter()

const user = computed(() => auth.user)
const roles = computed(() => (user.value?.roles ?? []).map((role) => role.name).join(', '))
// The Super Admin belongs to no organisation: "Platform", as in the context pill.
const organisation = computed(() => user.value?.organisationName ?? t('layout.platform'))

// FR-A1: an account on a temporary password lands here (app/guard.ts) with the form already open; once it is
// changed, the rest of the app opens and the user goes on to the dashboard.
const temporary = computed(() => auth.mustChangePassword)
const changing = ref(temporary.value)
function changed() {
  message.success(t('profile.password.changed'))
  if (temporary.value) {
    auth.passwordChanged()
    void router.push({ name: 'dashboard' })
  }
}
</script>

<template>
  <div v-if="user" class="profile">
    <PageHeader :title="t('profile.title')" />
    <NCard :title="t('profile.account.title')" data-test="profile-account">
      <dl class="details">
        <div>
          <dt>{{ t('profile.account.name') }}</dt>
          <dd data-test="profile-name">{{ user.displayName }}</dd>
        </div>
        <div>
          <dt>{{ t('profile.account.email') }}</dt>
          <dd data-test="profile-email">{{ user.email }}</dd>
        </div>
        <div>
          <dt>{{ t('profile.account.role') }}</dt>
          <dd data-test="profile-role">{{ roles }}</dd>
        </div>
        <div>
          <dt>{{ t('profile.account.organisation') }}</dt>
          <dd data-test="profile-organisation">{{ organisation }}</dd>
        </div>
      </dl>
    </NCard>
    <!-- On a temporary password nothing else opens yet (FR-A1). -->
    <MyLicenceCard v-if="user.driver && !temporary" />
    <NCard :title="t('profile.password.cardTitle')" data-test="profile-password">
      <NAlert v-if="user.isDemo" type="info" data-test="profile-shared">
        {{ t('profile.password.shared') }}
      </NAlert>
      <template v-else>
        <NAlert v-if="temporary" type="warning" class="temporary" data-test="profile-temporary">
          {{ t('profile.password.temporary') }}
        </NAlert>
        <p class="hint">{{ t('profile.password.hint') }}</p>
        <NButton data-test="change-password" @click="changing = true">
          {{ t('profile.password.open') }}
        </NButton>
        <ChangePasswordDrawer v-model:show="changing" @changed="changed" />
      </template>
    </NCard>
  </div>
</template>

<style scoped>
.profile {
  display: flex;
  flex-direction: column;
  gap: 16px;
  max-width: 720px;
}

.profile :deep(.page-header) {
  margin-bottom: 4px;
}

.details {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(260px, 1fr));
  gap: 16px;
  margin: 0;
}

dt {
  color: var(--fc-text-secondary);
}

dd {
  margin: 4px 0 0;
  overflow-wrap: anywhere;
}

.temporary {
  margin-bottom: 12px;
}

.hint {
  margin: 0 0 12px;
  color: var(--fc-text-secondary);
}
</style>
