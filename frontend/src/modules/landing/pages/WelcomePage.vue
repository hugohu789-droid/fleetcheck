<script setup lang="ts">
import { NButton, NCard } from 'naive-ui'
import { onMounted } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'

import { useAuthStore, useDemoAccounts } from '@/modules/auth'
import { brand } from '@/shared/brand'
import BrandMark from '@/shared/components/BrandMark.vue'
import DemoBanner from '@/shared/components/DemoBanner.vue'

import costsShot from '../assets/costs-phone.jpg'
import dashboardShot from '../assets/dashboard.jpg'
import vehicleShot from '../assets/vehicle.jpg'

// The public page for someone who has not signed in. It claims only what the app does today; the pictures are of the
// real app on demo data (specs/landing.md says how to take them again).
const { t } = useI18n()
const auth = useAuthStore()

// Asked here already, so the demo wakes while the visitor reads. Without demo mode there is no demo to try.
const demo = useDemoAccounts()
onMounted(demo.load)

const features = [
  { key: 'due', image: dashboardShot, width: 1280, height: 800 },
  { key: 'why', image: vehicleShot, width: 1280, height: 800 },
  { key: 'costs', image: costsShot, width: 390, height: 780 },
] as const
const steps = ['manager', 'driver', 'rental'] as const
const questions = ['live', 'legal', 'email', 'phone', 'data', 'price'] as const
</script>

<template>
  <div class="welcome" data-test="welcome">
    <DemoBanner v-if="demo.demoMode.value" detail />
    <header class="bar">
      <span class="name"><BrandMark :size="28" /></span>
      <nav :aria-label="t('landing.nav')">
        <RouterLink v-if="auth.isSignedIn" :to="{ name: 'dashboard' }" data-test="open-app">{{
          t('landing.openApp')
        }}</RouterLink>
        <RouterLink v-else :to="{ name: 'login' }" data-test="to-sign-in">{{
          t('landing.signIn')
        }}</RouterLink>
      </nav>
    </header>

    <main>
      <section class="hero">
        <p class="status" data-test="edition">{{ t('landing.edition') }}</p>
        <h1>{{ t('landing.title') }}</h1>
        <p class="lead">{{ t('landing.lead') }}</p>
        <div class="buttons">
          <RouterLink
            v-if="demo.demoMode.value"
            v-slot="{ navigate, href }"
            :to="{ name: 'login' }"
            custom
          >
            <NButton
              tag="a"
              type="primary"
              size="large"
              :href="href"
              data-test="try-demo"
              @click="navigate"
            >
              {{ t('landing.tryDemo') }}
            </NButton>
          </RouterLink>
          <NButton
            tag="a"
            size="large"
            :href="brand.sourceUrl"
            target="_blank"
            rel="noopener noreferrer"
            data-test="view-source"
          >
            {{ t('landing.viewSource') }}
          </NButton>
        </div>
        <p v-if="demo.demoMode.value" class="secondary">{{ t('landing.demoNote') }}</p>
      </section>

      <section v-if="demo.demoMode.value" data-test="steps">
        <h2>{{ t('landing.steps.title') }}</h2>
        <p class="text">{{ t('landing.steps.lead') }}</p>
        <ol class="cards">
          <li v-for="(step, i) in steps" :key="step">
            <NCard size="small" :title="`${i + 1}. ${t(`landing.steps.${step}.title`)}`">
              {{ t(`landing.steps.${step}.text`) }}
            </NCard>
          </li>
        </ol>
      </section>

      <section>
        <h2>{{ t('landing.problem.title') }}</h2>
        <p class="text">{{ t('landing.problem.text') }}</p>
      </section>

      <section>
        <h2>{{ t('landing.features.title') }}</h2>
        <div
          v-for="feature in features"
          :key="feature.key"
          class="feature"
          :class="feature.key"
          data-test="feature"
        >
          <div>
            <h3>{{ t(`landing.features.${feature.key}.title`) }}</h3>
            <p class="text">{{ t(`landing.features.${feature.key}.text`) }}</p>
          </div>
          <img
            :src="feature.image"
            :alt="t(`landing.features.${feature.key}.alt`)"
            :width="feature.width"
            :height="feature.height"
            loading="lazy"
          />
        </div>
        <p class="secondary">{{ t('landing.features.pictures') }}</p>
      </section>

      <section>
        <h2>{{ t('landing.use.title') }}</h2>
        <p class="text">{{ t('landing.use.personal') }}</p>
        <p class="text">{{ t('landing.use.organisation') }}</p>
      </section>

      <section>
        <h2>{{ t('landing.faq.title') }}</h2>
        <details v-for="question in questions" :key="question" data-test="question">
          <summary>{{ t(`landing.faq.${question}.q`) }}</summary>
          <p class="text">{{ t(`landing.faq.${question}.a`) }}</p>
        </details>
      </section>
    </main>

    <footer class="secondary" data-test="footer">
      <p>{{ t('landing.footer.about') }}</p>
      <p>{{ t('landing.footer.licence') }}</p>
      <p class="links">
        <a :href="brand.sourceUrl" target="_blank" rel="noopener noreferrer" data-test="source">{{
          t('landing.footer.source')
        }}</a>
        <a
          :href="`${brand.sourceUrl}/blob/main/LICENSE`"
          target="_blank"
          rel="noopener noreferrer"
          data-test="licence"
          >{{ t('landing.footer.licenceLink') }}</a
        >
        <a
          :href="`${brand.sourceUrl}/blob/main/COMMERCIAL-LICENSING.md`"
          target="_blank"
          rel="noopener noreferrer"
          data-test="organisations"
          >{{ t('landing.footer.organisations') }}</a
        >
        <a
          href="/third-party-licences.txt"
          target="_blank"
          rel="noopener noreferrer"
          data-test="third-party"
          >{{ t('landing.footer.thirdParty') }}</a
        >
        <a :href="`mailto:${brand.contactEmail}`" data-test="contact">{{
          t('landing.footer.contact')
        }}</a>
      </p>
    </footer>
  </div>
</template>

<style scoped>
.welcome {
  /* The banner sticks to the top of the scrolling layout. */
  width: 100%;
  min-width: 0;
}

.welcome > .demo-banner {
  position: sticky;
  top: 0;
  z-index: 1;
}

.bar,
main,
footer {
  box-sizing: border-box;
  max-width: 1040px;
  margin: 0 auto;
  padding: 16px;
}

.bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
}

.name {
  color: var(--fc-primary);
  font-size: 20px;
  font-weight: 600;
}

main {
  display: grid;
  gap: 48px;
}

/* A grid item is as wide as its widest content unless told otherwise: a picture would push past the window. */
main > * {
  min-width: 0;
}

.hero {
  display: grid;
  gap: 16px;
  justify-items: start;
  padding: 32px 0 0;
}

h1 {
  max-width: 18em;
  margin: 0;
  font-size: clamp(28px, 6vw, 44px);
  line-height: 1.15;
}

h2 {
  margin: 0 0 12px;
  font-size: 24px;
}

h3 {
  margin: 0 0 8px;
  font-size: 18px;
}

p {
  margin: 0;
}

.lead {
  max-width: 38em;
  font-size: 18px;
  line-height: 1.5;
}

.text {
  max-width: 42em;
  line-height: 1.6;
}

.text + .text {
  margin-top: 8px;
}

.secondary {
  color: var(--fc-text-secondary);
}

.status {
  padding: 2px 10px;
  border: 1px solid var(--fc-border);
  border-radius: 999px;
  background: var(--fc-surface);
  font-size: 13px;
}

.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
}

.feature {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 2fr);
  gap: 16px 32px;
  align-items: center;
  margin-bottom: 32px;
}

.feature img {
  width: 100%;
  height: auto;
  border: 1px solid var(--fc-border);
  border-radius: 8px;
}

.feature.costs img {
  max-width: 280px;
}

@media (max-width: 767px) {
  .feature {
    grid-template-columns: minmax(0, 1fr);
  }
}

.cards {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(240px, 100%), 1fr));
  gap: 12px;
  margin: 12px 0 0;
  padding: 0;
  list-style: none;
}

details {
  padding: 12px 0;
  border-bottom: 1px solid var(--fc-border);
}

summary {
  cursor: pointer;
  font-weight: 600;
}

details .text {
  margin-top: 8px;
}

footer {
  display: grid;
  gap: 8px;
  margin-top: 48px;
  padding-bottom: 32px;
  border-top: 1px solid var(--fc-border);
}

.links {
  display: flex;
  flex-wrap: wrap;
  gap: 8px 24px;
}
</style>
