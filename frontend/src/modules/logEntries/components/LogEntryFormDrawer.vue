<script setup lang="ts">
import { NAlert, NButton, NDatePicker, NForm, NFormItem, NSelect } from 'naive-ui'
import { computed, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import { isAfterToday } from '@/shared/utils/dates'

import { useLogEntryForm } from '../composables/useLogEntryForm'
import { costTypes, maintenanceTypes, type LogEntry } from '../types'

import LogEntryFields from './LogEntryFields.vue'

// Adds an entry to a vehicle, or changes one (specs/maintenance-and-usage.md, "Vehicle log", task 2). The type comes
// first and decides the fields; an existing entry keeps its type. One column: drivers fill it in at the pump.
const props = defineProps<{ vehicleId: string; plate: string; entry?: LogEntry | null }>()
const show = defineModel<boolean>('show', { required: true })
const emit = defineEmits<{ saved: []; stale: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
const { form, shown, saving, fieldErrors, formError, start, save } = useLogEntryForm()
watch(show, (open) => {
  if (open) start(props.entry ?? null)
})

// The types the user may add; an existing entry's own.
const typeOptions = computed(() => {
  const types = props.entry
    ? [props.entry.type]
    : [
        ...(auth.hasPermission('cost:write') ? costTypes : []),
        ...(auth.hasPermission('maintenance:write') ? maintenanceTypes : []),
      ]
  return types.map((value) => ({ value, label: t(`logEntries.types.${value}`) }))
})

async function submit() {
  const result = await save(props.vehicleId)
  if (result === 'saved') {
    show.value = false
    emit('saved')
  } else if (result === 'stale') emit('stale')
}
</script>

<template>
  <FormDrawer
    v-model:show="show"
    :title="t(entry ? 'logEntries.form.editTitle' : 'logEntries.form.addTitle', { plate })"
  >
    <NForm @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <NFormItem
        :label="t('logEntries.form.type')"
        :validation-status="fieldErrors.type ? 'error' : undefined"
        :feedback="fieldErrors.type"
        data-test="type-item"
      >
        <NSelect
          v-model:value="form.type"
          placeholder=""
          :options="typeOptions"
          :disabled="Boolean(entry)"
          :input-props="{ 'aria-label': t('logEntries.form.type') }"
          data-test="entry-type"
        />
      </NFormItem>
      <template v-if="form.type">
        <NFormItem
          :label="t('logEntries.form.date')"
          :validation-status="fieldErrors.date ? 'error' : undefined"
          :feedback="fieldErrors.date"
          data-test="date-item"
        >
          <!-- A compliance entry has its record's date. -->
          <NDatePicker
            v-model:formatted-value="form.date"
            placeholder=""
            value-format="yyyy-MM-dd"
            type="date"
            :is-date-disabled="isAfterToday"
            :disabled="form.type === 'compliance'"
            data-test="entry-date"
          />
        </NFormItem>
        <LogEntryFields v-model="form" :shown="shown" :errors="fieldErrors" :is-new="!entry" />
      </template>
      <div class="actions">
        <NButton :disabled="saving" data-test="cancel" @click="show = false">{{
          t('logEntries.form.cancel')
        }}</NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving"
          data-test="submit"
          >{{ t(entry ? 'logEntries.form.save' : 'logEntries.form.add') }}</NButton
        >
      </div>
    </NForm>
  </FormDrawer>
</template>

<style scoped>
.error {
  margin-bottom: 16px;
}

.actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}
</style>
