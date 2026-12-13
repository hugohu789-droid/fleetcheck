<script setup lang="ts">
import { ArrowLeft, Building2 } from 'lucide-vue-next'
import { NButton, NCard, NDescriptions, NDescriptionsItem, NIcon } from 'naive-ui'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute } from 'vue-router'

import { useAuthStore } from '@/modules/auth'
import { OrganisationUsersCard } from '@/modules/users'
import EmptyState from '@/shared/components/EmptyState.vue'
import PageHeader from '@/shared/components/PageHeader.vue'
import PageState from '@/shared/components/PageState.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { useBreakpoints, breakpointsTailwind } from '@vueuse/core'

import OrganisationFormDrawer from '../components/OrganisationFormDrawer.vue'
import OrganisationStatusDialog from '../components/OrganisationStatusDialog.vue'
import { useOrganisation } from '../composables/useOrganisation'
import { organisationStatusType } from '../status'
import type { Address, Organisation, OrganisationStatus } from '../types'

const { t } = useI18n()
const auth = useAuthStore()
const route = useRoute()
const organisationId = computed(() => String(route.params.organisationId))
const { organisation, loading, failed, notFound, reload } = useOrganisation(organisationId)

const editing = ref(false)
const changingStatus = ref(false)
// A write answers the organisation as it now is, so the page shows it without reading it again.
function saved(changed: Organisation) {
  organisation.value = changed
}
const status = computed(() => organisation.value?.status as OrganisationStatus | undefined)

// Two columns of fields from 768 px, one on a phone.
const wide = useBreakpoints(breakpointsTailwind).greaterOrEqual('md')
const columns = computed(() => (wide.value ? 2 : 1))
// Labels quieter than the values they name.
const labelStyle = { color: 'var(--fc-text-secondary)' }

function addressLines(address: Address) {
  return [
    address.line1,
    address.line2,
    address.city,
    [address.region, address.postcode].filter(Boolean).join(' '),
    address.country,
  ].filter((line): line is string => Boolean(line))
}
</script>

<template>
  <section>
    <RouterLink :to="{ name: 'tenants' }" class="back" data-test="back-to-list">
      <NIcon aria-hidden="true"><ArrowLeft /></NIcon>
      {{ t('organisations.detail.back') }}
    </RouterLink>
    <PageHeader
      :title="organisation?.tradingName ?? t('organisations.detail.title')"
      :subtitle="organisation?.code"
    >
      <template v-if="organisation && status" #actions>
        <StatusTag
          :label="t(`organisations.statuses.${status}`)"
          :type="organisationStatusType[status]"
        />
        <NButton data-test="edit-organisation" @click="editing = true">
          {{ t('organisations.write.edit') }}
        </NButton>
        <NButton data-test="change-status" @click="changingStatus = true">
          {{ t('organisations.status.change') }}
        </NButton>
      </template>
    </PageHeader>
    <template v-if="organisation">
      <OrganisationFormDrawer
        v-model:show="editing"
        :organisation="organisation"
        @saved="saved"
        @stale="reload"
      />
      <OrganisationStatusDialog
        v-model:show="changingStatus"
        :organisation="organisation"
        @saved="saved"
        @stale="reload"
      />
    </template>

    <EmptyState
      v-if="notFound"
      :icon="Building2"
      :title="t('organisations.detail.notFound')"
      :description="t('organisations.detail.notFoundHint')"
    />
    <PageState
      v-else
      :loading="loading"
      :failed="failed"
      :empty="false"
      :empty-title="''"
      @retry="reload"
    >
      <div v-if="organisation" class="sections" data-test="organisation-detail">
        <NCard :title="t('organisations.detail.sections.organisation')" size="small">
          <NDescriptions :column="columns" label-placement="top" :label-style="labelStyle">
            <NDescriptionsItem :label="t('organisations.detail.fields.legalName')">
              <span data-test="legal-name">{{
                organisation.legalName ?? t('organisations.detail.notSet')
              }}</span>
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.jurisdiction')">
              {{ organisation.jurisdictionCode ?? t('organisations.detail.notSet') }}
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.nzbn')">
              <span class="num" data-test="nzbn">
                {{ organisation.nzbn ?? t('organisations.detail.none') }}
              </span>
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.gstNumber')">
              <span class="num" data-test="gst-number">
                {{ organisation.gstNumber ?? t('organisations.detail.none') }}
              </span>
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.timeZone')">
              {{ organisation.timeZone }}
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.currency')">
              {{ organisation.currency ?? t('organisations.detail.notSet') }}
            </NDescriptionsItem>
          </NDescriptions>
        </NCard>

        <NCard :title="t('organisations.detail.sections.contact')" size="small">
          <NDescriptions :column="columns" label-placement="top" :label-style="labelStyle">
            <NDescriptionsItem :label="t('organisations.detail.fields.contactName')">
              {{ organisation.primaryContact?.name ?? t('organisations.detail.notSet') }}
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.contactEmail')">
              <span class="wrap">{{
                organisation.primaryContact?.email ?? t('organisations.detail.notSet')
              }}</span>
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.contactPhone')">
              <span data-test="contact-phone">
                {{ organisation.primaryContact?.phone ?? t('organisations.detail.none') }}
              </span>
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.billingEmail')">
              <span class="wrap">{{
                organisation.billingEmail ?? t('organisations.detail.notSet')
              }}</span>
            </NDescriptionsItem>
          </NDescriptions>
        </NCard>

        <NCard :title="t('organisations.detail.sections.addresses')" size="small">
          <NDescriptions :column="columns" label-placement="top" :label-style="labelStyle">
            <NDescriptionsItem :label="t('organisations.detail.fields.physicalAddress')">
              <address v-if="organisation.physicalAddress" data-test="physical-address">
                <span v-for="line in addressLines(organisation.physicalAddress)" :key="line">
                  {{ line }}
                </span>
              </address>
              <span v-else data-test="physical-address">{{
                t('organisations.detail.notSet')
              }}</span>
            </NDescriptionsItem>
            <NDescriptionsItem :label="t('organisations.detail.fields.postalAddress')">
              <address v-if="organisation.postalAddress" data-test="postal-address">
                <span v-for="line in addressLines(organisation.postalAddress)" :key="line">
                  {{ line }}
                </span>
              </address>
              <span v-else data-test="postal-address">
                {{ t('organisations.detail.sameAsPhysical') }}
              </span>
            </NDescriptionsItem>
          </NDescriptions>
        </NCard>

        <NCard :title="t('organisations.detail.sections.notes')" size="small">
          <p class="notes" data-test="internal-notes">
            {{ organisation.internalNotes || t('organisations.detail.noNotes') }}
          </p>
        </NCard>

        <NCard
          v-if="auth.filesEnabled"
          :title="t('organisations.detail.sections.settings')"
          size="small"
        >
          <NDescriptions :column="columns" label-placement="top" :label-style="labelStyle">
            <NDescriptionsItem :label="t('organisations.detail.fields.maxFileSizeMb')">
              <span class="num" data-test="max-file-size-shown">{{
                organisation.maxFileSizeMb
              }}</span>
            </NDescriptionsItem>
          </NDescriptions>
        </NCard>

        <OrganisationUsersCard :key="organisation.id" :organisation-id="organisation.id" />
      </div>
    </PageState>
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

.sections {
  display: grid;
  gap: 16px;
}

/* Equal columns, so the fields line up from one card to the next. */
.sections :deep(.n-descriptions-table) {
  table-layout: fixed;
}

address {
  display: flex;
  flex-direction: column;
  font-style: normal;
}

/* Long email addresses break rather than push the page wider than a phone. */
.wrap {
  overflow-wrap: anywhere;
}

.notes {
  margin: 0;
  white-space: pre-wrap;
}
</style>
