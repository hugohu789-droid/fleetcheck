<script setup lang="ts">
import { ChevronDown, LogOut, User } from 'lucide-vue-next'
import { NButton, NDropdown, NIcon, useMessage, type DropdownOption } from 'naive-ui'
import { computed, h, ref, type Component } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { testId } from './testId'

// Header right, 4: name and role, opening Profile and Sign out. On a phone only the name fits.
defineProps<{ showRole: boolean }>()

const { t, te } = useI18n()
const auth = useAuthStore()
const router = useRouter()
const message = useMessage()

const icon = (component: Component) => () => h(NIcon, null, { default: () => h(component) })
const roleLabel = computed(() => {
  const code = auth.user?.roles[0]
  return code && te(`roles.${code}`) ? t(`roles.${code}`) : ''
})
const options = computed<DropdownOption[]>(() => [
  { key: 'profile', label: t('menu.profile'), icon: icon(User), props: testId('profile') },
  { key: 'signOut', label: t('layout.signOut'), icon: icon(LogOut), props: testId('sign-out') },
])

const signingOut = ref(false)
async function onSelect(key: string | number) {
  if (key === 'profile') {
    await router.push({ name: 'profile' })
    return
  }
  signingOut.value = true
  try {
    await auth.logout()
  } catch {
    // Still signed in at the server (auth store, logout): say so, so the user can try again.
    message.error(t('layout.signOutFailed'))
    return
  } finally {
    signingOut.value = false
  }
  await router.push({ name: 'login' })
}
</script>

<template>
  <NDropdown
    v-if="auth.user"
    trigger="click"
    placement="bottom-end"
    :options="options"
    @select="onSelect"
  >
    <NButton quaternary class="user-button" :loading="signingOut" data-test="user-menu">
      <span class="user">
        <span class="user-name" :title="auth.user.displayName" data-test="user-name">
          {{ auth.user.displayName }}
        </span>
        <span v-if="showRole && roleLabel" class="user-role caption" data-test="user-role">
          {{ roleLabel }}
        </span>
      </span>
      <NIcon class="chevron"><ChevronDown /></NIcon>
    </NButton>
  </NDropdown>
</template>

<style scoped>
/* NFR-1, 360 px: the user's name shrinks (as does the breadcrumb), so the header's buttons always fit. */
.user-button {
  flex-shrink: 1;
  min-width: 0;
  max-width: 220px;
}

/* Naive UI's button does not shrink (flex-shrink: 0), and its content box keeps its text's width, so
   the name could not ellipsis and a long one ran past the window at 360 px. */
.user-button :deep(.n-button__content) {
  min-width: 0;
}

.user {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  min-width: 0;
  line-height: 1.2;
}

.user-name {
  max-width: 100%;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.user-role {
  color: var(--fc-text-secondary);
}

.chevron {
  margin-left: 4px;
}
</style>
