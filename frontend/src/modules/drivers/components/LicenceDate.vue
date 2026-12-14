<script setup lang="ts">
import { useI18n } from 'vue-i18n'

import StatusTag from '@/shared/components/StatusTag.vue'
import { formatDate } from '@/shared/utils/dates'

import { licenceTag } from '../licence'
import type { DriverLicence } from '../types'

// A licence's expiry date, and what it means today (specs/vehicles.md, "Driver licences and their reminder").
defineProps<{ licence: DriverLicence }>()
const { t } = useI18n()
</script>

<template>
  <span class="licence" data-test="licence">
    <span v-if="licence.expiresOn">{{ formatDate(licence.expiresOn) }}</span>
    <span v-else class="none">{{ t('drivers.licence.statuses.none') }}</span>
    <StatusTag
      v-if="licenceTag[licence.status]"
      :label="t(`drivers.licence.statuses.${licence.status}`)"
      :type="licenceTag[licence.status]!"
    />
  </span>
</template>

<style scoped>
.licence {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 4px 8px;
  align-items: center;
}

.none {
  color: var(--fc-text-secondary);
}
</style>
