<script setup lang="ts">
import { NFormItem, NInputNumber, NRadio, NRadioGroup } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import { paymentMethods } from '@/modules/logEntries'

// What a compliance record cost ("Vehicle log", task 2): optional, and only for a user who may add costs. With an
// amount the API also makes a log entry of it.
const amount = defineModel<number | null>('amount', { required: true })
const gstAmount = defineModel<number | null>('gstAmount', { required: true })
const paymentMethod = defineModel<string>('paymentMethod', { required: true })
defineProps<{ item: (path: 'amount' | 'gstAmount' | 'paymentMethod') => Record<string, unknown> }>()
const { t } = useI18n()
</script>

<template>
  <NFormItem :label="t('logEntries.form.amount')" v-bind="item('amount')">
    <NInputNumber
      v-model:value="amount"
      placeholder=""
      :show-button="false"
      :input-props="{ name: 'amount', inputmode: 'decimal' }"
      data-test="record-amount-input"
    />
  </NFormItem>
  <template v-if="amount !== null">
    <NFormItem :label="t('logEntries.form.gstAmount')" v-bind="item('gstAmount')">
      <NInputNumber
        v-model:value="gstAmount"
        placeholder=""
        :show-button="false"
        :input-props="{ name: 'gstAmount', inputmode: 'decimal' }"
        data-test="record-gst-input"
      />
    </NFormItem>
    <NFormItem :label="t('logEntries.form.paymentMethod')" v-bind="item('paymentMethod')">
      <NRadioGroup v-model:value="paymentMethod" name="paymentMethod">
        <NRadio v-for="method in paymentMethods" :key="method" :value="method">{{
          t(`logEntries.paymentMethods.${method}`)
        }}</NRadio>
      </NRadioGroup>
    </NFormItem>
  </template>
</template>
