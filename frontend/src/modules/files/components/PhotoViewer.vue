<script setup lang="ts">
import { useEventListener } from '@vueuse/core'
import { ChevronLeft, ChevronRight, X } from 'lucide-vue-next'
import { NButton, NIcon, NModal, NSpin } from 'naive-ui'
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'

import { usePicture } from '../composables/usePicture'
import type { StoredFile } from '../types'

// A vehicle's photos, large, over the page (specs/vehicles.md, "Vehicle photos"). Escape, the close button and a click
// outside close it; the arrow keys move, and go round at either end so a button never disappears under the focus.
const props = defineProps<{ photos: StoredFile[]; name: string }>()
/** The photo shown, or null while closed. */
const index = defineModel<number | null>('index', { required: true })
const { t } = useI18n()

const show = computed({
  get: () => index.value !== null && props.photos.length > 0,
  set: (open) => {
    if (!open) index.value = null
  },
})
// The last one shown is kept while it closes, so it does not change under the user's eyes; none is read before that.
const at = ref<number | null>(null)
watch(index, (opened) => {
  if (opened !== null) at.value = opened
})
const { url, failed } = usePicture(() =>
  at.value === null ? null : (props.photos[at.value]?.id ?? null),
)

function move(by: number) {
  if (index.value === null || props.photos.length < 2) return
  index.value = (index.value + by + props.photos.length) % props.photos.length
}
useEventListener('keydown', (event: KeyboardEvent) => {
  if (!show.value) return
  if (event.key === 'ArrowLeft') move(-1)
  if (event.key === 'ArrowRight') move(1)
})
</script>

<template>
  <NModal v-model:show="show">
    <div
      class="viewer"
      role="dialog"
      aria-modal="true"
      :aria-label="t('files.title', { name })"
      data-test="photo-viewer"
    >
      <header class="bar">
        <strong class="name">{{ name }}</strong>
        <span v-if="photos.length > 1" class="num" aria-live="polite" data-test="photo-number">{{
          t('files.number', { number: (at ?? 0) + 1, total: photos.length })
        }}</span>
        <NButton
          quaternary
          class="close"
          :aria-label="t('files.close')"
          data-test="photo-close"
          @click="show = false"
        >
          <template #icon>
            <NIcon aria-hidden="true"><X /></NIcon>
          </template>
        </NButton>
      </header>
      <div class="stage">
        <img
          v-if="url"
          :src="url"
          :alt="t('files.photoOf', { name, number: (at ?? 0) + 1 })"
          data-test="photo-large"
        />
        <p v-else-if="failed" data-test="photo-failed">{{ t('files.cannotOpen') }}</p>
        <NSpin v-else />
      </div>
      <footer v-if="photos.length > 1" class="moves">
        <NButton :aria-label="t('files.previous')" data-test="photo-previous" @click="move(-1)">
          <template #icon>
            <NIcon aria-hidden="true"><ChevronLeft /></NIcon>
          </template>
        </NButton>
        <NButton :aria-label="t('files.next')" data-test="photo-next" @click="move(1)">
          <template #icon>
            <NIcon aria-hidden="true"><ChevronRight /></NIcon>
          </template>
        </NButton>
      </footer>
    </div>
  </NModal>
</template>

<style scoped>
.viewer {
  box-sizing: border-box;
  display: grid;
  gap: 12px;
  width: min(1100px, calc(100vw - 32px));
  padding: 12px 16px 16px;
  color: var(--fc-text);
  background: var(--fc-surface);
  border-radius: 8px;
}

.bar {
  display: flex;
  gap: 12px;
  align-items: center;
}

.name {
  min-width: 0;
  font-family: var(--fc-font-mono);
  overflow-wrap: anywhere;
}

.num {
  color: var(--fc-text-secondary);
}

.close {
  margin-left: auto;
}

/* One height for every photo, so the buttons stay where they are while moving. */
.stage {
  display: grid;
  place-items: center;
  height: min(70vh, 760px);
  overflow: hidden;
  background: var(--fc-page);
  border-radius: 6px;
}

.stage img {
  width: 100%;
  height: 100%;
  min-height: 0;
  object-fit: contain;
}

.moves {
  display: flex;
  gap: 12px;
  justify-content: center;
}

@media (width < 768px) {
  .stage {
    height: 60vh;
  }
}
</style>
