<script setup lang="ts">
import { NLayout } from 'naive-ui'
import { RouterView } from 'vue-router'
</script>

<template>
  <!-- Pages without the menu (login, errors). The page centres itself with margin: auto, which,
       unlike align-items: center, scrolls instead of cutting off the top when it is taller than the screen. -->
  <NLayout position="absolute" content-style="display: flex; min-height: 100%; padding: 16px;">
    <RouterView />
  </NLayout>
</template>
