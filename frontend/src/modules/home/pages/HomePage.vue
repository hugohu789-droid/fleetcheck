<script setup lang="ts">
import { NH1, NP } from 'naive-ui'
import { useI18n } from 'vue-i18n'

const { t } = useI18n()
</script>

<template>
  <section>
    <NH1>{{ t('home.title') }}</NH1>
    <NP>{{ t('home.intro') }}</NP>
  </section>
</template>
