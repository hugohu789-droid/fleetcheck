<script setup lang="ts">
import {
  NAlert,
  NButton,
  NCheckbox,
  NForm,
  NFormItem,
  NInput,
  NInputNumber,
  NSelect,
  type FormInst,
} from 'naive-ui'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import { problemCode } from '@/shared/api/errors'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import { useForm } from '@/shared/composables/useForm'

import { createOrganisation, updateOrganisation } from '../api/organisations'
import {
  organisationFormFields,
  useOrganisationForm,
  type OrganisationFormField,
} from '../composables/useOrganisationForm'
import { writeErrorMessage } from '../forms'
import {
  countries,
  currencies,
  jurisdictions,
  timeZones,
  type CreatedOrganisation,
  type Organisation,
} from '../types'

// Creates an organisation with its first Org Admin, or edits `organisation` when given (FR-T1, FR-T5).
// The status is changed on its own (OrganisationStatusDialog).
const props = defineProps<{ organisation?: Organisation | null }>()
const show = defineModel<boolean>('show', { required: true })
// `created`: with the first admin's temporary password, shown once. `stale`: 409 row-changed.
const emit = defineEmits<{
  created: [created: CreatedOrganisation]
  saved: [organisation: Organisation]
  stale: []
}>()

const { t } = useI18n()
const auth = useAuthStore()
const editing = computed(() => !!props.organisation)
// Where files are off the setting is not shown, and left out of the request, which keeps it as it is.
const hasFileLimit = computed(() => editing.value && auth.filesEnabled)
const saving = ref(false)
const formRef = ref<FormInst | null>(null)
const { form, fill, fields, firstAdmin, chooseJurisdiction, rules } = useOrganisationForm(t)
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(organisationFormFields)

// Each time the drawer opens it starts from the organisation (editing) or empty (adding).
watch(show, (open) => {
  if (!open) return
  fill(props.organisation)
  clearErrors()
  formRef.value?.restoreValidation()
})

const plain = (codes: readonly string[]) => codes.map((value) => ({ value, label: value }))
const jurisdictionOptions = jurisdictions.map((value) => ({
  value,
  label: t(`organisations.jurisdictions.${value}`),
}))

async function submit() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is wrong; nothing is sent.
  }
  clearErrors()
  saving.value = true
  try {
    if (props.organisation) {
      const saved = await updateOrganisation(props.organisation.id, {
        ...fields(),
        ...(hasFileLimit.value ? { maxFileSizeMb: form.maxFileSizeMb } : {}),
        rowVersion: props.organisation.rowVersion,
      })
      show.value = false
      emit('saved', saved)
    } else {
      const created = await createOrganisation({ ...fields(), firstAdmin: firstAdmin() })
      show.value = false
      emit('created', created)
    }
  } catch (e) {
    formError.value = writeErrorMessage(e, showServerErrors, t)
    if (problemCode(e) === 'row-changed') emit('stale')
  } finally {
    saving.value = false
  }
}

// One input per field, with its rule and the server's error for it under it.
const item = (path: OrganisationFormField) => ({
  path,
  rule: rules[path],
  validationStatus: fieldErrors[path] ? ('error' as const) : undefined,
  feedback: fieldErrors[path],
  'data-test': `${path}-item`,
})
const addressParts = ['line1', 'line2', 'city', 'region', 'postcode'] as const
</script>

<template>
  <FormDrawer
    v-model:show="show"
    :title="t(editing ? 'organisations.write.editTitle' : 'organisations.write.addTitle')"
  >
    <NForm ref="formRef" :model="form" @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>

      <h3 class="group">{{ t('organisations.detail.sections.organisation') }}</h3>
      <NFormItem :label="t('organisations.columns.tradingName')" v-bind="item('tradingName')">
        <NInput v-model:value="form.tradingName" placeholder="" data-test="trading-name" />
      </NFormItem>
      <NFormItem :label="t('organisations.detail.fields.legalName')" v-bind="item('legalName')">
        <NInput v-model:value="form.legalName" placeholder="" data-test="legal-name" />
      </NFormItem>
      <div class="pair">
        <NFormItem :label="t('organisations.detail.fields.nzbn')" v-bind="item('nzbn')">
          <NInput v-model:value="form.nzbn" placeholder="" data-test="nzbn" />
        </NFormItem>
        <NFormItem :label="t('organisations.detail.fields.gstNumber')" v-bind="item('gstNumber')">
          <NInput v-model:value="form.gstNumber" placeholder="" data-test="gst-number" />
        </NFormItem>
      </div>
      <NFormItem
        :label="t('organisations.detail.fields.jurisdiction')"
        v-bind="item('jurisdictionCode')"
      >
        <NSelect
          :value="form.jurisdictionCode"
          placeholder=""
          :options="jurisdictionOptions"
          data-test="jurisdiction"
          @update:value="chooseJurisdiction"
        />
      </NFormItem>
      <div class="pair">
        <NFormItem :label="t('organisations.detail.fields.timeZone')" v-bind="item('timeZone')">
          <NSelect
            v-model:value="form.timeZone"
            placeholder=""
            :options="plain(timeZones)"
            data-test="time-zone"
          />
        </NFormItem>
        <NFormItem :label="t('organisations.detail.fields.currency')" v-bind="item('currency')">
          <NSelect
            v-model:value="form.currency"
            placeholder=""
            :options="plain(currencies)"
            data-test="currency"
          />
        </NFormItem>
      </div>

      <h3 class="group">{{ t('organisations.detail.sections.contact') }}</h3>
      <NFormItem
        :label="t('organisations.detail.fields.contactName')"
        v-bind="item('primaryContact.name')"
      >
        <NInput v-model:value="form.primaryContact.name" placeholder="" data-test="contact-name" />
      </NFormItem>
      <div class="pair">
        <NFormItem
          :label="t('organisations.detail.fields.contactEmail')"
          v-bind="item('primaryContact.email')"
        >
          <NInput
            v-model:value="form.primaryContact.email"
            placeholder=""
            :input-props="{ type: 'email' }"
            data-test="contact-email"
          />
        </NFormItem>
        <NFormItem
          :label="t('organisations.detail.fields.contactPhone')"
          v-bind="item('primaryContact.phone')"
        >
          <NInput
            v-model:value="form.primaryContact.phone"
            placeholder=""
            data-test="contact-phone"
          />
        </NFormItem>
      </div>
      <NFormItem
        :label="t('organisations.detail.fields.billingEmail')"
        v-bind="item('billingEmail')"
      >
        <NInput
          v-model:value="form.billingEmail"
          placeholder=""
          :input-props="{ type: 'email' }"
          data-test="billing-email"
        />
      </NFormItem>

      <h3 class="group">{{ t('organisations.detail.fields.physicalAddress') }}</h3>
      <NFormItem
        v-for="part in addressParts"
        :key="`physical-${part}`"
        :label="t(`organisations.write.address.${part}`)"
        v-bind="item(`physicalAddress.${part}`)"
      >
        <NInput
          v-model:value="form.physicalAddress[part]"
          placeholder=""
          :data-test="`physical-${part}`"
        />
      </NFormItem>
      <NFormItem
        :label="t('organisations.write.address.country')"
        v-bind="item('physicalAddress.country')"
      >
        <NSelect
          v-model:value="form.physicalAddress.country"
          placeholder=""
          :options="plain(countries)"
          data-test="physical-country"
        />
      </NFormItem>

      <NCheckbox v-model:checked="form.separatePostal" class="postal" data-test="separate-postal">
        {{ t('organisations.write.separatePostal') }}
      </NCheckbox>
      <template v-if="form.separatePostal">
        <h3 class="group">{{ t('organisations.detail.fields.postalAddress') }}</h3>
        <NFormItem
          v-for="part in addressParts"
          :key="`postal-${part}`"
          :label="t(`organisations.write.address.${part}`)"
          v-bind="item(`postalAddress.${part}`)"
        >
          <NInput
            v-model:value="form.postalAddress[part]"
            placeholder=""
            :data-test="`postal-${part}`"
          />
        </NFormItem>
        <NFormItem
          :label="t('organisations.write.address.country')"
          v-bind="item('postalAddress.country')"
        >
          <NSelect
            v-model:value="form.postalAddress.country"
            placeholder=""
            :options="plain(countries)"
            data-test="postal-country"
          />
        </NFormItem>
      </template>

      <h3 class="group">{{ t('organisations.detail.sections.notes') }}</h3>
      <NFormItem :show-label="false" v-bind="item('internalNotes')">
        <NInput
          v-model:value="form.internalNotes"
          type="textarea"
          placeholder=""
          :autosize="{ minRows: 2, maxRows: 6 }"
          data-test="internal-notes"
        />
      </NFormItem>

      <template v-if="hasFileLimit">
        <h3 class="group">{{ t('organisations.detail.sections.settings') }}</h3>
        <NFormItem
          :label="t('organisations.detail.fields.maxFileSizeMb')"
          v-bind="item('maxFileSizeMb')"
        >
          <NInputNumber
            v-model:value="form.maxFileSizeMb"
            placeholder=""
            data-test="max-file-size"
          />
        </NFormItem>
      </template>

      <template v-if="!editing">
        <h3 class="group">{{ t('organisations.write.firstAdmin') }}</h3>
        <p class="hint">{{ t('organisations.write.firstAdminHint') }}</p>
        <NFormItem
          :label="t('organisations.write.firstAdminName')"
          v-bind="item('firstAdmin.displayName')"
        >
          <NInput
            v-model:value="form.firstAdmin.displayName"
            placeholder=""
            data-test="first-admin-name"
          />
        </NFormItem>
        <NFormItem
          :label="t('organisations.write.firstAdminEmail')"
          v-bind="item('firstAdmin.email')"
        >
          <NInput
            v-model:value="form.firstAdmin.email"
            placeholder=""
            :input-props="{ type: 'email', autocomplete: 'off' }"
            data-test="first-admin-email"
          />
        </NFormItem>
      </template>

      <div class="actions">
        <NButton :disabled="saving" data-test="cancel" @click="show = false">{{
          t('organisations.write.cancel')
        }}</NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving"
          data-test="submit"
        >
          {{ t(editing ? 'organisations.write.save' : 'organisations.write.create') }}
        </NButton>
      </div>
    </NForm>
  </FormDrawer>
</template>

<style scoped>
.error {
  margin-bottom: 16px;
}

.group {
  margin: 8px 0 12px;
  font-size: 14px;
  font-weight: 600;
}

.hint {
  margin: -4px 0 12px;
  font-size: 13px;
  color: var(--fc-text-secondary);
}

.postal {
  margin-bottom: 16px;
}

/* Two short inputs side by side, one under the other on a phone (360 px). */
.pair {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
  column-gap: 12px;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
