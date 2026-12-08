<script setup lang="ts">
import { breakpointsTailwind, useBreakpoints } from '@vueuse/core'
import { NDrawer, NDrawerContent } from 'naive-ui'
import { computed } from 'vue'

// Every form opens in this drawer (docs/frontend.md, Forms), from the right, sized as
// docs/design-system.md section 4.2: 560 px from 1024 px, 80% from 768 px, full width below.
// Escape and the close button close it, as does a click outside it (NFR-4).
defineProps<{ title: string }>()
const show = defineModel<boolean>('show', { required: true })

const breakpoints = useBreakpoints(breakpointsTailwind)
const lg = breakpoints.greaterOrEqual('lg')
const md = breakpoints.greaterOrEqual('md')
const width = computed(() => (lg.value ? 560 : md.value ? '80%' : '100%'))
</script>

<template>
  <NDrawer v-model:show="show" :width="width" placement="right">
    <NDrawerContent :title="title" closable>
      <slot />
    </NDrawerContent>
  </NDrawer>
</template>
