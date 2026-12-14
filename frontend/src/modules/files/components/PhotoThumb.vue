<script setup lang="ts">
import { Truck } from 'lucide-vue-next'
import { NIcon } from 'naive-ui'
import { useI18n } from 'vue-i18n'

import { usePicture } from '../composables/usePicture'

// The small picture of a vehicle's photo, which opens the large one; without a photo a quiet truck of the same size, so
// what stands beside it stays in line (specs/vehicles.md, "Vehicle photos"). It fills the width it is given.
const props = withDefaults(
  defineProps<{
    fileId: string | null
    label: string
    size?: 'small' | 'full'
    iconSize?: number
  }>(),
  { size: 'small', iconSize: 22 },
)
defineEmits<{ open: [] }>()
const { t } = useI18n()
const { url, failed } = usePicture(() => props.fileId, props.size === 'small' ? 'small' : undefined)
</script>

<template>
  <button
    v-if="fileId && !failed"
    type="button"
    class="thumb photo"
    :aria-label="t('files.openLarge', { name: label })"
    data-test="photo-thumb"
    @click="$emit('open')"
  >
    <img v-if="url" :src="url" alt="" />
  </button>
  <span v-else class="thumb none" data-test="no-photo">
    <NIcon :size="iconSize" aria-hidden="true"><Truck /></NIcon>
  </span>
</template>

<style scoped>
.thumb {
  box-sizing: border-box;
  display: grid;
  place-items: center;
  width: 100%;
  aspect-ratio: 4 / 3;
  padding: 0;
  overflow: hidden;
  background: var(--fc-page);
  border: 1px solid var(--fc-border);
  border-radius: 6px;
}

.photo {
  cursor: zoom-in;
}

.photo:hover {
  border-color: var(--fc-primary);
}

.photo:focus-visible {
  outline: 2px solid var(--fc-primary);
  outline-offset: 2px;
}

.photo img {
  width: 100%;
  height: 100%;
  min-height: 0;
  object-fit: cover;
}

.none {
  color: var(--fc-text-secondary);
}

.none > * {
  opacity: 0.5;
}
</style>
