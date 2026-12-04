import { createPinia, setActivePinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createApp, nextTick } from 'vue'

import { palettes, themeCssVars, themeOverrides, useThemeStore } from '@/app/theme'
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

describe('theme tokens (docs/design-system.md, sections 2 and 3)', () => {
  it('lays each palette over Naive UI: primary, surfaces, text, statuses and fonts', () => {
    for (const [name, p] of Object.entries(palettes)) {
      const { common, Button, Typography, Card } = themeOverrides(p, name === 'dark')
      expect(common).toMatchObject({
        primaryColor: p.primary,
        primaryColorHover: p.primaryHover,
        primaryColorPressed: p.primaryPressed,
        bodyColor: p.page,
        cardColor: p.surface,
        borderColor: p.border,
        textColor1: p.text,
        textColor3: p.textSecondary,
        successColor: p.success.fg,
        warningColor: p.warning.fg,
        errorColor: p.error.fg,
        infoColor: p.info.fg,
        fontSize: '14px',
      })
      expect(common?.fontFamily).toMatch(/^"Inter Variable", Inter,/)
      expect(common?.fontFamilyMono).toMatch(/^"JetBrains Mono",/)
      expect(Button?.textColorPrimary).toBe(p.onPrimary)
      expect(Typography).toMatchObject({ headerFontSize1: '20px', headerFontWeight: '600' })
      expect(Card).toMatchObject({ titleFontSizeMedium: '15px', titleFontWeight: '600' })
    }
  })

  it('uses the page colour, not white, for text on the dark primary button', () => {
    expect(palettes.dark.onPrimary).toBe(palettes.dark.page)
    expect(palettes.light.onPrimary).toBe('#FFFFFF')
  })

  it('gives dark popovers the raised surface so they stand apart from cards', () => {
    expect(themeOverrides(palettes.dark, true).common?.popoverColor).toBe(
      palettes.dark.surfaceRaised,
    )
    expect(themeOverrides(palettes.light, false).common?.popoverColor).toBe(palettes.light.surface)
  })

  it('exposes the status backgrounds, which Naive UI has no slot for, as CSS custom properties', () => {
    const vars = themeCssVars(palettes.light)
    expect(vars).toMatchObject({
      '--fc-success-bg': '#DCFCE7',
      '--fc-warning-bg': '#FEF3C7',
      '--fc-error-bg': '#FEE2E2',
      '--fc-info-bg': '#E0F2FE',
      '--fc-primary': '#0F766E',
      '--fc-text-secondary': '#475569',
    })
  })
})
