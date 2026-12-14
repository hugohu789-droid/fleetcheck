<script setup lang="ts">
import { NAlert, NButton } from 'naive-ui'
import { computed, onScopeDispose, ref } from 'vue'
import { useI18n } from 'vue-i18n'

import { useAuthStore } from '@/modules/auth'

import {
  formatSize,
  jpegName,
  makeThumbnail,
  PhotoError,
  pictureTypes,
  shrinkPhoto,
} from '../photo'
import { maxFiles, type ChosenPhoto } from '../types'

// Photos chosen before there is a vehicle to add them to (specs/vehicles.md, "Vehicle photos"): made smaller at once, so
// the user sees what will be sent; the form sends them after the vehicle is saved.
defineProps<{ disabled: boolean }>()
const photos = defineModel<ChosenPhoto[]>('photos', { required: true })
/** While photos are made smaller; the form waits for them. */
const preparing = defineModel<boolean>('preparing', { required: true })
const { t } = useI18n()
const auth = useAuthStore()
const limitMb = computed(() => Number(auth.user?.maxFileSizeMb ?? 1))

const input = ref<HTMLInputElement | null>(null)
const errors = ref<string[]>([])
// The form's list can already be another one when this goes, so the addresses are kept here.
const urls = new Set<string>()
let gone = false

async function choose(event: Event) {
  const picker = event.target as HTMLInputElement
  const files = Array.from(picker.files ?? [])
  picker.value = '' // The same photo can be chosen again.
  if (files.length === 0) return
  preparing.value = true
  errors.value = []
  let chosen = photos.value
  for (const file of files) {
    if (chosen.length >= maxFiles) {
      errors.value.push(t('files.tooMany', { max: maxFiles }))
      break
    }
    try {
      const photo = await shrinkPhoto(file, limitMb.value * 1024 * 1024)
      const thumbnail = await makeThumbnail(photo)
      if (gone) return // The form was closed meanwhile.
      const url = URL.createObjectURL(thumbnail)
      urls.add(url)
      const name = jpegName(file.name)
      chosen = [...chosen, { name, originalSize: file.size, photo, thumbnail, url }]
      photos.value = chosen
    } catch (e) {
      const reason = e instanceof PhotoError ? e.reason : 'notPicture'
      errors.value.push(`${file.name}: ${t(`files.errors.${reason}`, { limit: limitMb.value })}`)
    }
  }
  if (!gone) preparing.value = false
}

function letGo(url: string) {
  URL.revokeObjectURL(url)
  urls.delete(url)
}
function leaveOut(photo: ChosenPhoto) {
  photos.value = photos.value.filter((p) => p.url !== photo.url)
  letGo(photo.url)
}
onScopeDispose(() => {
  gone = true
  urls.forEach(letGo)
})
</script>

<template>
  <div class="picker" data-test="photo-picker">
    <p class="note" data-test="picker-hint">
      {{ t('files.vehicleHint', { limit: limitMb, max: maxFiles }) }}
    </p>
    <NAlert v-if="errors.length" type="error" data-test="picker-error">
      <div v-for="error in errors" :key="error">{{ error }}</div>
    </NAlert>
    <ul v-if="photos.length" class="list">
      <li v-for="photo in photos" :key="photo.url" class="chosen" data-test="chosen-photo">
        <img :src="photo.url" alt="" />
        <div class="text">
          <span class="name">{{ photo.name }}</span>
          <span class="note num">{{
            t('files.sentAs', {
              from: formatSize(photo.originalSize),
              to: formatSize(photo.photo.size),
            })
          }}</span>
        </div>
        <NButton
          size="small"
          :disabled="disabled || preparing"
          :aria-label="t('files.leaveOut', { name: photo.name })"
          data-test="leave-out"
          @click="leaveOut(photo)"
          >{{ t('files.remove') }}</NButton
        >
      </li>
    </ul>
    <input
      ref="input"
      type="file"
      multiple
      hidden
      :aria-label="t('files.add')"
      :accept="pictureTypes.join()"
      data-test="picker-input"
      @change="choose"
    />
    <NButton
      v-if="photos.length < maxFiles"
      :loading="preparing"
      :disabled="disabled || preparing"
      data-test="choose-photo"
      @click="input?.click()"
      >{{ t('files.add') }}</NButton
    >
  </div>
</template>

<style scoped>
.picker {
  display: grid;
  gap: 12px;
  justify-items: start;
  width: 100%;
}

.note {
  margin: 0;
  color: var(--fc-text-secondary);
}

.list {
  display: grid;
  gap: 8px;
  width: 100%;
  padding: 0;
  margin: 0;
  list-style: none;
}

.chosen {
  display: flex;
  gap: 12px;
  align-items: center;
}

.chosen img {
  flex-shrink: 0;
  width: 64px;
  height: 48px;
  object-fit: cover;
  border: 1px solid var(--fc-border);
  border-radius: 6px;
}

.text {
  display: grid;
  flex: 1;
  min-width: 0;
}

.name {
  overflow-wrap: anywhere;
}
</style>
