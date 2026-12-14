<script setup lang="ts">
import { NAlert, NButton } from 'naive-ui'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'
import { errorStatus, fieldErrors } from '@/shared/api/errors'
import FormDrawer from '@/shared/components/FormDrawer.vue'

import { addFile, removeFile } from '../api/files'
import {
  formatSize,
  jpegName,
  makeThumbnail,
  PhotoError,
  pictureTypes,
  shrinkPhoto,
} from '../photo'
import { maxFiles, type FilesOwner, type StoredFile } from '../types'

import FilePreview from './FilePreview.vue'

// The receipts and photos of a log entry or a compliance record (specs/maintenance-and-usage.md, "Vehicle log",
// task 3), or the photos of a vehicle (specs/vehicles.md, "Vehicle photos"). Open while there is an owner.
const owner = defineModel<FilesOwner | null>('owner', { required: true })
// `changed`: the photos the owner has now. `stale`: the list shows something gone or past the time to change it.
const emit = defineEmits<{ changed: [id: string, files: StoredFile[]]; stale: [] }>()

const { t } = useI18n()
const auth = useAuthStore()
const limitMb = computed(() => Number(auth.user?.maxFileSizeMb ?? 1))

const show = computed({
  get: () => owner.value !== null,
  set: (open) => {
    if (!open) owner.value = null
  },
})
// Kept while the drawer closes, so it does not change under the user's eyes.
const shown = ref<FilesOwner | null>(null)
const error = ref<string | null>(null)
// What the photo just added was made smaller to.
const sent = ref<string | null>(null)
const busy = ref<'adding' | string | null>(null) // `adding`, or the ID of the photo being removed.
const input = ref<HTMLInputElement | null>(null)
watch(owner, (opened) => {
  if (!opened) return
  shown.value = { ...opened }
  error.value = null
  sent.value = null
  busy.value = null
})

/** Runs one write; what it answers is not shown in a drawer opened for another entry or record since. */
async function write(name: string, action: (of: FilesOwner) => Promise<StoredFile[]>) {
  const of = shown.value
  if (!of || busy.value) return
  busy.value = name
  error.value = null
  sent.value = null
  try {
    of.files = await action(of)
    emit('changed', of.id, of.files)
  } catch (e) {
    if (shown.value === of) error.value = message(e)
    if ([403, 404].includes(errorStatus(e) ?? 0)) emit('stale')
  } finally {
    if (shown.value === of) busy.value = null
  }
}

async function add(event: Event) {
  const picker = event.target as HTMLInputElement
  const file = picker.files?.[0]
  picker.value = '' // The same photo can be chosen again after a refusal.
  if (!file) return
  await write('adding', async (of) => {
    const photo = await shrinkPhoto(file, limitMb.value * 1024 * 1024)
    const thumbnail = of.kind === 'vehicle' ? await makeThumbnail(photo) : undefined
    const added = await addFile(of, photo, jpegName(file.name), thumbnail)
    if (shown.value === of)
      sent.value = t('files.sent', { from: formatSize(file.size), to: formatSize(photo.size) })
    return [...of.files, added]
  })
}

const remove = (file: StoredFile) =>
  write(file.id, async (of) => {
    await removeFile(file.id)
    return of.files.filter((f) => f.id !== file.id)
  })

function message(e: unknown): string {
  if (e instanceof PhotoError) return t(`files.errors.${e.reason}`, { limit: limitMb.value })
  const refused = fieldErrors(e).file
  if (refused) return refused
  switch (errorStatus(e)) {
    case 403:
      return t('files.errors.forbidden')
    case 404:
      return t('files.errors.notFound')
    case undefined:
      return t('files.errors.unreachable')
    default:
      return t('files.errors.failed')
  }
}
</script>

<template>
  <FormDrawer v-model:show="show" :title="t('files.title', { name: shown?.name ?? '' })">
    <template v-if="shown">
      <NAlert v-if="error" type="error" class="error" data-test="files-error">{{ error }}</NAlert>
      <p v-if="sent" class="note" role="status" data-test="files-sent">{{ sent }}</p>
      <p v-if="shown.files.length === 0" class="note" data-test="no-files">
        {{ t('files.none') }}
      </p>
      <ul v-else class="list">
        <FilePreview
          v-for="file in shown.files"
          :key="file.id"
          :file="file"
          :can-remove="shown.canChange"
          :removing="busy === file.id"
          @remove="remove(file)"
        />
      </ul>
      <p v-if="shown.canChange && shown.noNew" class="note" data-test="files-no-new">
        {{ t('files.archived') }}
      </p>
      <template v-else-if="shown.canChange">
        <p v-if="shown.files.length >= maxFiles" class="note" data-test="files-full">
          {{ t('files.full', { max: maxFiles }) }}
        </p>
        <template v-else>
          <p class="note" data-test="files-hint">
            {{
              t(shown.kind === 'vehicle' ? 'files.vehicleHint' : 'files.hint', {
                limit: limitMb,
                max: maxFiles,
              })
            }}
          </p>
          <p v-if="shown.kind === 'record'" class="note" data-test="files-price-note">
            {{ t('files.priceNote') }}
          </p>
          <input
            ref="input"
            type="file"
            hidden
            :aria-label="t('files.add')"
            :accept="pictureTypes.join()"
            data-test="file-input"
            @change="add"
          />
          <NButton
            type="primary"
            :loading="busy === 'adding'"
            :disabled="busy !== null"
            data-test="add-file"
            @click="input?.click()"
            >{{ t('files.add') }}</NButton
          >
        </template>
      </template>
    </template>
  </FormDrawer>
</template>

<style scoped>
.error {
  margin-bottom: 16px;
}

.list {
  display: grid;
  gap: 20px;
  margin: 0 0 20px;
  padding: 0;
  list-style: none;
}

.note {
  margin: 0 0 12px;
  color: var(--fc-text-secondary);
}
</style>
