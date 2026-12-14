<script setup lang="ts">
import { NButton, NCard } from 'naive-ui'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'

import PageState from '@/shared/components/PageState.vue'
import { useLoad } from '@/shared/composables/useLoad'

import { getMyLicence, setMyLicence } from '../api/drivers'

import LicenceDate from './LicenceDate.vue'
import LicenceFormDrawer from './LicenceFormDrawer.vue'

// The signed-in user's own licence, on Profile; for a user linked to a driver. Unlinked since they signed in, the API
// answers 404 and there is no card.
const { t } = useI18n()
const { data: licence, loading, failed, notFound, reload } = useLoad(getMyLicence)
void reload()

const editing = ref(false)
async function store(expiresOn: string | null) {
  // The form opens from a licence that was read.
  licence.value = await setMyLicence(expiresOn, licence.value!.rowVersion)
}
</script>

<template>
  <NCard v-if="!notFound" :title="t('drivers.licence.title')" data-test="my-licence">
    <PageState
      :loading="loading && !licence"
      :failed="failed"
      :empty="false"
      :empty-title="''"
      @retry="reload"
    >
      <template v-if="licence">
        <p class="date">
          <span class="label">{{ t('drivers.licence.expiresOn') }}</span>
          <LicenceDate :licence="licence" />
        </p>
        <p class="hint">{{ t('drivers.licence.why') }}</p>
        <NButton data-test="edit-licence" @click="editing = true">{{
          t(licence.expiresOn ? 'drivers.licence.update' : 'drivers.licence.add')
        }}</NButton>
        <LicenceFormDrawer
          v-model:show="editing"
          :expires-on="licence.expiresOn"
          :store="store"
          @stale="reload"
        />
      </template>
    </PageState>
  </NCard>
</template>

<style scoped>
.date {
  display: flex;
  flex-wrap: wrap;
  gap: 4px 12px;
  align-items: center;
  margin: 0 0 8px;
}

.label,
.hint {
  color: var(--fc-text-secondary);
}

.hint {
  margin: 0 0 12px;
}
</style>
