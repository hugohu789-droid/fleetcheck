import { createPinia, setActivePinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createApp, nextTick } from 'vue'

import { useThemeStore } from '@/app/theme'
import { resetMedia, setSystemPrefersDark } from '@/shared/testing/matchMedia'

function freshStore() {
  const pinia = createPinia()
  pinia.use(piniaPluginPersistedstate)
  // Pinia applies plugins only once it is installed in an app, as it is in main.ts.
  createApp({}).use(pinia)
  setActivePinia(pinia)
  return useThemeStore()
}

describe('theme store (NFR-2)', () => {
  beforeEach(resetMedia)
  afterEach(resetMedia)

  it('follows a dark system setting until the user picks a theme', () => {
    setSystemPrefersDark(true)
    const theme = freshStore()

    expect(theme.preference).toBe('system')
    expect(theme.isDark).toBe(true)
  })

  it('follows a light system setting until the user picks a theme', () => {
    setSystemPrefersDark(false)

    expect(freshStore().isDark).toBe(false)
  })

  it('uses the picked theme over the system setting', () => {
    setSystemPrefersDark(true)
    const theme = freshStore()

    theme.setDark(false)

    expect(theme.preference).toBe('light')
    expect(theme.isDark).toBe(false)
  })

  it('remembers the picked theme for the next visit', async () => {
    freshStore().setDark(true)
    await nextTick()
    expect(localStorage.getItem('theme')).toContain('dark')

    // A new Pinia instance is a new page load; the plugin restores from localStorage.
    expect(freshStore().preference).toBe('dark')
  })
})
