<script setup lang="ts">
import { NAlert } from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import { useLoad } from '@/shared/composables/useLoad'
import { formatDate } from '@/shared/utils/dates'

import { getMyLicence } from '../api/drivers'

// The driver's own line at the top of the dashboard, from 60 days before their licence expires. When it cannot be read
// nothing is shown: the rest of the dashboard does not wait for it.
const { t } = useI18n()
const { data: licence, reload } = useLoad(getMyLicence)
void reload()

const expired = computed(() => licence.value?.status === 'overdue')
const urgent = computed(() => expired.value || licence.value?.status === 'due_soon')
</script>

<template>
  <NAlert
    v-if="licence?.expiresOn && urgent"
    :type="expired ? 'error' : 'warning'"
    data-test="my-licence-notice"
  >
    {{
      t(expired ? 'drivers.licence.mineExpired' : 'drivers.licence.mineDueSoon', {
        date: formatDate(licence.expiresOn),
      })
    }}
    <RouterLink :to="{ name: 'profile' }" class="link" data-test="update-my-licence">{{
      t('drivers.licence.update')
    }}</RouterLink>
  </NAlert>
</template>

<style scoped>
.link {
  color: inherit;
  font-weight: 600;
}
</style>
