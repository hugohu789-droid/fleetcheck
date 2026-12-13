<script setup lang="ts">
import {
  NCheckbox,
  NDatePicker,
  NFormItem,
  NInput,
  NInputNumber,
  NRadio,
  NRadioGroup,
} from 'naive-ui'
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'

import type { EntryForm, Field } from '../forms'
import { chargingPlaces, paymentMethods } from '../types'

// The fields of the chosen type, then those every entry has. Number inputs ask a phone for its number keyboard.
const form = defineModel<EntryForm>({ required: true })
const props = defineProps<{
  shown: Set<Field>
  errors: Partial<Record<Field, string>>
  /** Only a new entry adds its reading to the vehicle's. */
  isNew: boolean
}>()

const { t } = useI18n()
// Under a field: what is wrong with it, or else what it is for.
const hints = computed<Partial<Record<Field, string>>>(() => ({
  odometerKm: props.isNew ? t('logEntries.form.odometerHint') : undefined,
  nextServiceKm: t('logEntries.form.nextServiceHint'),
}))
const item = (field: Field) => ({
  label: t(`logEntries.form.${field}`),
  validationStatus: props.errors[field] ? ('error' as const) : undefined,
  feedback: props.errors[field] ?? hints.value[field],
  'data-test': `${field}-item`,
})
</script>

<template>
  <NFormItem v-if="shown.has('title')" v-bind="item('title')">
    <NInput
      v-model:value="form.title"
      placeholder=""
      :input-props="{ name: 'title' }"
      data-test="entry-title"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('description')" v-bind="item('description')">
    <NInput
      v-model:value="form.description"
      placeholder=""
      type="textarea"
      :autosize="{ minRows: 2 }"
      :input-props="{ name: 'description' }"
      data-test="entry-description"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('litres')" v-bind="item('litres')">
    <NInputNumber
      v-model:value="form.litres"
      placeholder=""
      class="full"
      :show-button="false"
      :input-props="{ name: 'litres', inputmode: 'decimal' }"
      data-test="entry-litres"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('isFullTank')" :show-label="false" data-test="isFullTank-item">
    <NCheckbox v-model:checked="form.isFullTank" data-test="entry-isFullTank">{{
      t('logEntries.form.isFullTank')
    }}</NCheckbox>
  </NFormItem>
  <NFormItem v-if="shown.has('kwh')" v-bind="item('kwh')">
    <NInputNumber
      v-model:value="form.kwh"
      placeholder=""
      class="full"
      :show-button="false"
      :input-props="{ name: 'kwh', inputmode: 'decimal' }"
      data-test="entry-kwh"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('chargingPlace')" v-bind="item('chargingPlace')">
    <NRadioGroup v-model:value="form.chargingPlace" name="chargingPlace">
      <NRadio v-for="place in chargingPlaces" :key="place" :value="place">{{
        t(`logEntries.chargingPlaces.${place}`)
      }}</NRadio>
    </NRadioGroup>
  </NFormItem>
  <NFormItem v-if="shown.has('amount')" v-bind="item('amount')">
    <NInputNumber
      v-model:value="form.amount"
      placeholder=""
      class="full"
      :show-button="false"
      :input-props="{ name: 'amount', inputmode: 'decimal' }"
      data-test="entry-amount"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('gstAmount')" v-bind="item('gstAmount')">
    <NInputNumber
      v-model:value="form.gstAmount"
      placeholder=""
      class="full"
      :show-button="false"
      :input-props="{ name: 'gstAmount', inputmode: 'decimal' }"
      data-test="entry-gstAmount"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('paymentMethod')" v-bind="item('paymentMethod')">
    <NRadioGroup v-model:value="form.paymentMethod" name="paymentMethod">
      <NRadio v-for="method in paymentMethods" :key="method" :value="method">{{
        t(`logEntries.paymentMethods.${method}`)
      }}</NRadio>
    </NRadioGroup>
  </NFormItem>
  <NFormItem v-if="shown.has('supplier')" v-bind="item('supplier')">
    <NInput
      v-model:value="form.supplier"
      placeholder=""
      :input-props="{ name: 'supplier' }"
      data-test="entry-supplier"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('odometerKm')" v-bind="item('odometerKm')">
    <NInputNumber
      v-model:value="form.odometerKm"
      placeholder=""
      class="full"
      :show-button="false"
      :input-props="{ name: 'odometerKm', inputmode: 'numeric' }"
      data-test="entry-odometerKm"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('nextServiceDate')" v-bind="item('nextServiceDate')">
    <NDatePicker
      v-model:formatted-value="form.nextServiceDate"
      placeholder=""
      value-format="yyyy-MM-dd"
      type="date"
      clearable
      data-test="entry-nextServiceDate"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('nextServiceKm')" v-bind="item('nextServiceKm')">
    <NInputNumber
      v-model:value="form.nextServiceKm"
      placeholder=""
      class="full"
      :show-button="false"
      :input-props="{ name: 'nextServiceKm', inputmode: 'numeric' }"
      data-test="entry-nextServiceKm"
    />
  </NFormItem>
  <NFormItem v-if="shown.has('notes')" v-bind="item('notes')">
    <NInput
      v-model:value="form.notes"
      placeholder=""
      type="textarea"
      :autosize="{ minRows: 2 }"
      :input-props="{ name: 'notes' }"
      data-test="entry-notes"
    />
  </NFormItem>
</template>

<style scoped>
.full {
  width: 100%;
}
</style>
