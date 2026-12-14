<script setup lang="ts">
import { NButton } from 'naive-ui'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'

import type { StoredFile } from '../types'

import PhotoThumb from './PhotoThumb.vue'
import PhotoViewer from './PhotoViewer.vue'

// A vehicle's main photo with the others small under it (specs/vehicles.md, "Vehicle photos"). `change`: the user wants
// to add or remove photos.
defineProps<{ photos: StoredFile[]; name: string; canChange: boolean }>()
defineEmits<{ change: [] }>()
const { t } = useI18n()
const viewing = ref<number | null>(null)
</script>

<template>
  <div class="gallery" data-test="photo-gallery">
    <PhotoThumb
      :file-id="photos[0]?.id ?? null"
      :label="t('files.photoOf', { name, number: 1 })"
      size="full"
      :icon-size="56"
      @open="viewing = 0"
    />
    <ul v-if="photos.length > 1" class="others">
      <li v-for="(photo, i) in photos.slice(1)" :key="photo.id">
        <PhotoThumb
          :file-id="photo.id"
          :label="t('files.photoOf', { name, number: i + 2 })"
          @open="viewing = i + 1"
        />
      </li>
    </ul>
    <NButton v-if="canChange" size="small" data-test="change-photos" @click="$emit('change')">{{
      t(photos.length > 0 ? 'files.manage' : 'files.add')
    }}</NButton>
    <PhotoViewer v-model:index="viewing" :photos="photos" :name="name" />
  </div>
</template>

<style scoped>
.gallery {
  display: grid;
  gap: 8px;
  justify-items: start;
}

.others {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 8px;
  width: 100%;
  padding: 0;
  margin: 0;
  list-style: none;
}
</style>
