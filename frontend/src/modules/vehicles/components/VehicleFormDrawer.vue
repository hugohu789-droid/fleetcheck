<script setup lang="ts">
import {
  NAlert,
  NButton,
  NDatePicker,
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
import { addFile, PhotoPicker, type ChosenPhoto } from '@/modules/files'
import FormDrawer from '@/shared/components/FormDrawer.vue'
import { problemCode } from '@/shared/api/errors'
import { useForm } from '@/shared/composables/useForm'

import { createVehicle, updateVehicle } from '../api/vehicles'
import { useVehicleWrite } from '../composables/useVehicleWrite'
import { useVehicleForm, vehicleFormFields } from '../composables/useVehicleForm'
import { writeErrorMessage } from '../forms'
import { fuelTypes, jurisdictions, startStatuses, vehicleUses, type Vehicle } from '../types'

// Adds a vehicle, or edits the facts of `vehicle` when given (specs/vehicles.md, Demo v1, part 2).
// The operational status is chosen only when adding; afterwards it is changed on its own.
const props = defineProps<{ vehicle?: Vehicle | null }>()
const show = defineModel<boolean>('show', { required: true })
// `saved` names the photos of a new vehicle that could not be added.
// `stale`: the vehicle changed since it was read (409 row-changed); the page reads it again.
const emit = defineEmits<{ saved: [vehicle: Vehicle, photosNotAdded: string[]]; stale: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
const editing = computed(() => !!props.vehicle)
const photos = ref<ChosenPhoto[]>([])
const preparingPhotos = ref(false)
const { saving, run } = useVehicleWrite(async (id: string | null) => {
  if (id !== null) {
    const body = { ...facts(), rowVersion: props.vehicle?.rowVersion ?? null }
    return { vehicle: await updateVehicle(id, body), photosNotAdded: [] }
  }
  const chosen = photos.value
  const vehicle = await createVehicle({ ...facts(), operationalStatus: form.operationalStatus })
  return { vehicle, photosNotAdded: await sendPhotos(vehicle.id, chosen) }
})

/**
 * Sends the photos of the vehicle just added, one by one (specs/vehicles.md, "Vehicle photos"), and answers the names of
 * those that could not be added. The vehicle is there whatever happens to them.
 */
async function sendPhotos(vehicleId: string, chosen: ChosenPhoto[]): Promise<string[]> {
  const notAdded: string[] = []
  for (const [i, { photo, thumbnail, name }] of chosen.entries()) {
    try {
      await addFile({ kind: 'vehicle', id: vehicleId }, photo, name, thumbnail)
    } catch {
      // With its number: some phones give every photo the same name.
      notAdded.push(t('files.numbered', { n: i + 1, name }))
    }
  }
  return notAdded
}

const formRef = ref<FormInst | null>(null)
const { form, fill, facts, rules } = useVehicleForm(t)
const { fieldErrors, formError, clearErrors, showServerErrors } = useForm(vehicleFormFields)

// Each time the drawer opens it starts from the vehicle (editing) or empty (adding).
watch(show, (open) => {
  if (!open) return
  fill(props.vehicle)
  photos.value = []
  preparingPhotos.value = false
  clearErrors()
  formRef.value?.restoreValidation()
})

const options = (codes: readonly string[], group: string) =>
  codes.map((value) => ({ value, label: t(`vehicles.${group}.${value}`) }))
const jurisdictionOptions = jurisdictions.map((value) => ({
  value,
  label: t(`vehicles.jurisdictions.${value}`),
}))

async function submit() {
  try {
    await formRef.value?.validate()
  } catch {
    return // The rules show what is wrong; nothing is sent.
  }
  clearErrors()
  try {
    const saved = await run(props.vehicle?.id ?? null)
    show.value = false
    emit('saved', saved.vehicle, saved.photosNotAdded)
  } catch (e) {
    formError.value = writeErrorMessage(e, showServerErrors, t)
    if (problemCode(e) === 'row-changed') emit('stale')
  }
}

// One input per fact, with the server's error for it under it.
const item = (path: (typeof vehicleFormFields)[number]) => ({
  path,
  validationStatus: fieldErrors[path] ? ('error' as const) : undefined,
  feedback: fieldErrors[path],
  'data-test': `${path}-item`,
})
</script>

<template>
  <FormDrawer
    v-model:show="show"
    :title="t(editing ? 'vehicles.write.editTitle' : 'vehicles.write.addTitle')"
    :busy="saving"
  >
    <NForm ref="formRef" :model="form" :rules="rules" @submit.prevent="submit">
      <NAlert v-if="formError" type="error" class="error" data-test="form-error">{{
        formError
      }}</NAlert>
      <NFormItem :label="t('vehicles.columns.plate')" v-bind="item('plate')">
        <NInput
          v-model:value="form.plate"
          placeholder=""
          :input-props="{ name: 'plate', autocomplete: 'off' }"
          data-test="plate"
        />
      </NFormItem>
      <NFormItem :label="t('vehicles.detail.fields.vin')" v-bind="item('vin')">
        <NInput
          v-model:value="form.vin"
          placeholder=""
          :input-props="{ name: 'vin', autocomplete: 'off' }"
          data-test="vin"
        />
      </NFormItem>
      <div class="pair">
        <NFormItem :label="t('vehicles.write.make')" v-bind="item('make')">
          <NInput
            v-model:value="form.make"
            placeholder=""
            :input-props="{ name: 'make' }"
            data-test="make"
          />
        </NFormItem>
        <NFormItem :label="t('vehicles.write.model')" v-bind="item('model')">
          <NInput
            v-model:value="form.model"
            placeholder=""
            :input-props="{ name: 'model' }"
            data-test="model"
          />
        </NFormItem>
      </div>
      <div class="pair">
        <NFormItem :label="t('vehicles.write.year')" v-bind="item('year')">
          <NInputNumber
            v-model:value="form.year"
            placeholder=""
            :show-button="false"
            :input-props="{ name: 'year' }"
            data-test="year"
          />
        </NFormItem>
        <NFormItem :label="t('vehicles.write.gvmKg')" v-bind="item('gvmKg')">
          <NInputNumber
            v-model:value="form.gvmKg"
            placeholder=""
            :show-button="false"
            :input-props="{ name: 'gvmKg' }"
            data-test="gvm"
          />
        </NFormItem>
      </div>
      <NFormItem
        :label="t('vehicles.detail.fields.jurisdiction')"
        v-bind="item('jurisdictionCode')"
      >
        <NSelect
          v-model:value="form.jurisdictionCode"
          placeholder=""
          :options="jurisdictionOptions"
          data-test="jurisdiction"
        />
      </NFormItem>
      <div class="pair">
        <NFormItem :label="t('vehicles.detail.fields.use')" v-bind="item('use')">
          <NSelect
            v-model:value="form.use"
            placeholder=""
            :options="options(vehicleUses, 'uses')"
            data-test="use"
          />
        </NFormItem>
        <NFormItem :label="t('vehicles.detail.fields.fuelType')" v-bind="item('fuelType')">
          <NSelect
            v-model:value="form.fuelType"
            placeholder=""
            :options="options(fuelTypes, 'fuelTypes')"
            data-test="fuel"
          />
        </NFormItem>
      </div>
      <div class="pair">
        <NFormItem
          :label="t('vehicles.detail.fields.firstRegisteredNz')"
          v-bind="item('firstRegisteredNz')"
        >
          <NDatePicker
            v-model:formatted-value="form.firstRegisteredNz"
            placeholder=""
            value-format="yyyy-MM-dd"
            type="date"
            clearable
            data-test="first-registered-nz"
          />
        </NFormItem>
        <NFormItem
          :label="t('vehicles.detail.fields.firstRegisteredAnywhere')"
          v-bind="item('firstRegisteredAnywhere')"
        >
          <NDatePicker
            v-model:formatted-value="form.firstRegisteredAnywhere"
            placeholder=""
            value-format="yyyy-MM-dd"
            type="date"
            clearable
            data-test="first-registered-anywhere"
          />
        </NFormItem>
      </div>
      <NFormItem
        v-if="!editing"
        :label="t('vehicles.columns.operationalStatus')"
        v-bind="item('operationalStatus')"
      >
        <NSelect
          v-model:value="form.operationalStatus"
          placeholder=""
          :options="options(startStatuses, 'operationalStatuses')"
          data-test="start-status"
        />
      </NFormItem>
      <NFormItem v-if="!editing && auth.filesEnabled" :label="t('vehicles.write.photos')">
        <PhotoPicker
          v-model:photos="photos"
          v-model:preparing="preparingPhotos"
          :disabled="saving"
        />
      </NFormItem>
      <div class="actions">
        <NButton :disabled="saving" data-test="cancel" @click="show = false">{{
          t('vehicles.write.cancel')
        }}</NButton>
        <NButton
          type="primary"
          attr-type="submit"
          :loading="saving"
          :disabled="saving || preparingPhotos"
          data-test="submit"
        >
          {{ t(editing ? 'vehicles.write.save' : 'vehicles.write.add') }}
        </NButton>
      </div>
    </NForm>
  </FormDrawer>
</template>

<style scoped>
.error {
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
