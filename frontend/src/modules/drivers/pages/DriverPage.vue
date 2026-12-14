<script setup lang="ts">
import { ArrowLeft, IdCard } from 'lucide-vue-next'
import { NButton, NCard, NIcon, useMessage } from 'naive-ui'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import EmptyState from '@/shared/components/EmptyState.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { useLoad } from '@/shared/composables/useLoad'

import { getDriver, restoreDriver, setDriverLicence } from '../api/drivers'
import ArchiveDriverDialog from '../components/ArchiveDriverDialog.vue'
import AssignDrawer from '../components/AssignDrawer.vue'
import AssignmentList from '../components/AssignmentList.vue'
import DriverFormDrawer from '../components/DriverFormDrawer.vue'
import EndAssignmentDialog from '../components/EndAssignmentDialog.vue'
import LicenceDate from '../components/LicenceDate.vue'
import LicenceFormDrawer from '../components/LicenceFormDrawer.vue'
import { driverWriteError, isStale } from '../errors'
import type { DriverDetail, VehicleAssignment } from '../types'

// One driver: the user linked to them, and the vehicles they have and had (FR-V4).
const { t } = useI18n()
const message = useMessage()
const route = useRoute()
const auth = useAuthStore()
const driverId = computed(() => String(route.params.driverId))
const { data: driver, loading, failed, notFound, reload } = useLoad(() => getDriver(driverId.value))
watch(driverId, () => void reload(), { immediate: true })

const active = computed(() => driver.value?.status === 'active')
// Choosing a vehicle reads the vehicle list.
const canAssign = computed(
  () => active.value && auth.hasPermission('vehicle:assign') && auth.hasPermission('vehicle:read'),
)

const editing = ref(false)
const assigning = ref(false)
const archiving = ref(false)
const editingLicence = ref(false)
const ending = ref<VehicleAssignment | null>(null)
function saved(changed: DriverDetail) {
  driver.value = changed
}

async function storeLicence(expiresOn: string | null) {
  const { id, rowVersion } = driver.value! // The form is there only with a driver.
  saved(await setDriverLicence(id, expiresOn, rowVersion))
}

// Nothing else changes with it, so it is not confirmed first.
const restoring = ref(false)
async function restore() {
  if (!driver.value) return
  restoring.value = true
  try {
    saved(await restoreDriver(driver.value.id, driver.value.rowVersion))
  } catch (e) {
    message.error(driverWriteError(e, t))
    if (isStale(e)) void reload()
  } finally {
    restoring.value = false
  }
}
</script>

<template>
  <section>
    <RouterLink :to="{ name: 'drivers' }" class="back" data-test="back-to-list">
      <NIcon aria-hidden="true"><ArrowLeft /></NIcon>
      {{ t('drivers.detail.back') }}
    </RouterLink>
    <PageHeader :title="driver?.name ?? t('drivers.detail.title')">
      <template v-if="driver" #actions>
        <StatusTag
          :label="t(`drivers.statuses.${driver.status}`)"
          :type="active ? 'success' : 'default'"
          data-test="driver-status-tag"
        />
        <span v-permission="'driver:write'" class="buttons" data-test="driver-actions">
          <NButton data-test="edit-driver" @click="editing = true">{{
            t('drivers.detail.edit')
          }}</NButton>
          <NButton v-if="active" data-test="archive-driver" @click="archiving = true">{{
            t('drivers.archive.confirm')
          }}</NButton>
          <NButton
            v-else
            :loading="restoring"
            :disabled="restoring"
            data-test="restore-driver"
            @click="restore"
            >{{ t('drivers.detail.restore') }}</NButton
          >
        </span>
      </template>
    </PageHeader>

    <EmptyState
      v-if="notFound"
      :icon="IdCard"
      :title="t('drivers.detail.notFound')"
      :description="t('drivers.detail.notFoundHint')"
    />
    <PageState
      v-else
      :loading="loading"
      :failed="failed"
      :empty="false"
      :empty-title="''"
      @retry="reload"
    >
      <div v-if="driver" class="sections" data-test="driver-detail">
        <NCard :title="t('drivers.detail.details')" size="small">
          <dl>
            <dt>{{ t('drivers.columns.user') }}</dt>
            <dd data-test="linked-user">{{ driver.user?.displayName ?? t('drivers.noUser') }}</dd>
            <dt>{{ t('drivers.columns.vehicles') }}</dt>
            <dd>{{ driver.currentVehicleCount }}</dd>
            <template v-if="driver.licence">
              <dt>{{ t('drivers.licence.expiresOn') }}</dt>
              <dd class="licence">
                <LicenceDate :licence="driver.licence" />
                <NButton
                  v-if="active && auth.hasPermission('driver:write')"
                  size="small"
                  data-test="edit-licence"
                  @click="editingLicence = true"
                  >{{
                    t(driver.licence.expiresOn ? 'drivers.licence.update' : 'drivers.licence.add')
                  }}</NButton
                >
              </dd>
            </template>
          </dl>
        </NCard>
        <NCard :title="t('drivers.detail.vehicles')" size="small">
          <template v-if="canAssign" #header-extra>
            <NButton size="small" data-test="assign-vehicle" @click="assigning = true">{{
              t('drivers.assignments.assignVehicle')
            }}</NButton>
          </template>
          <AssignmentList
            v-if="driver.assignments.length"
            :assignments="driver.assignments"
            names="vehicle"
            @end="(a) => (ending = a)"
          />
          <p v-else class="none" data-test="no-assignments">{{ t('drivers.detail.none') }}</p>
        </NCard>
      </div>
    </PageState>

    <template v-if="driver">
      <DriverFormDrawer v-model:show="editing" :driver="driver" @saved="saved" />
      <ArchiveDriverDialog
        v-model:show="archiving"
        :driver="driver"
        @saved="saved"
        @stale="reload"
      />
      <AssignDrawer
        v-model:show="assigning"
        :driver-id="driver.id"
        :licence="driver.licence"
        @saved="reload"
        @stale="reload"
      />
      <LicenceFormDrawer
        v-model:show="editingLicence"
        :expires-on="driver.licence?.expiresOn ?? null"
        :store="storeLicence"
        @stale="reload"
      />
      <EndAssignmentDialog v-model:assignment="ending" @saved="reload" @stale="reload" />
    </template>
  </section>
</template>

<style scoped>
.back {
  display: inline-flex;
  gap: 4px;
  align-items: center;
  margin-bottom: 8px;
  color: var(--fc-text-secondary);
  text-decoration: none;
}

.back:hover,
.back:focus-visible {
  color: var(--fc-primary);
}

.buttons {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 8px;
}

.sections {
  display: grid;
  gap: 16px;
}

dl {
  display: grid;
  grid-template-columns: max-content minmax(0, 1fr);
  gap: 8px 24px;
  margin: 0;
}

dt,
.none {
  color: var(--fc-text-secondary);
}

dd {
  margin: 0;
  overflow-wrap: anywhere;
}

.licence {
  display: flex;
  flex-wrap: wrap;
  gap: 8px 12px;
  align-items: center;
}

.none {
  margin: 0;
}
</style>
