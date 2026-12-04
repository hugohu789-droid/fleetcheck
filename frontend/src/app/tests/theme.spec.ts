import { createPinia, setActivePinia } from 'pinia'
import piniaPluginPersistedstate from 'pinia-plugin-persistedstate'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { darkTheme, NConfigProvider, NTag } from 'naive-ui'
import { createApp, h, nextTick } from 'vue'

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
  it('holds exactly the colours of the design-system table (section 2.2)', () => {
    // Copied from docs/design-system.md by hand: a typo in theme.ts fails here, not only in review.
    expect(palettes).toEqual({
      light: {
        primary: '#0F766E',
        primaryHover: '#115E59',
        primaryPressed: '#134E4A',
        onPrimary: '#FFFFFF',
        page: '#F8FAFC',
        surface: '#FFFFFF',
        surfaceRaised: '#F1F5F9',
        border: '#E2E8F0',
        text: '#0F172A',
        textSecondary: '#475569',
        success: { fg: '#15803D', bg: '#DCFCE7' },
        warning: { fg: '#B45309', bg: '#FEF3C7' },
        error: { fg: '#B91C1C', bg: '#FEE2E2' },
        info: { fg: '#0369A1', bg: '#E0F2FE' },
      },
      dark: {
        primary: '#2DD4BF',
        primaryHover: '#5EEAD4',
        primaryPressed: '#14B8A6',
        onPrimary: '#0B1120',
        page: '#0B1120',
        surface: '#111827',
        surfaceRaised: '#1E293B',
        border: '#1F2937',
        text: '#F8FAFC',
        textSecondary: '#94A3B8',
        success: { fg: '#4ADE80', bg: '#14532D' },
        warning: { fg: '#FBBF24', bg: '#78350F' },
        error: { fg: '#F87171', bg: '#450A0A' },
        info: { fg: '#38BDF8', bg: '#082F49' },
      },
    })
  })

  it('lays each palette over Naive UI, key by key', () => {
    for (const [name, p] of Object.entries(palettes)) {
      const dark = name === 'dark'
      const status = (key: 'success' | 'warning' | 'error' | 'info') => ({
        [`${key}Color`]: p[key].fg,
        [`${key}ColorHover`]: p[key].fg,
        [`${key}ColorPressed`]: p[key].fg,
        [`${key}ColorSuppl`]: p[key].fg,
      })
      const tag = (key: 'success' | 'warning' | 'error' | 'info', Name: string) => ({
        [`color${Name}`]: p[key].bg,
        [`colorBordered${Name}`]: p[key].bg,
        [`textColor${Name}`]: p[key].fg,
      })
      // toEqual, not toMatchObject: a key dropped or pointed at the wrong token fails.
      expect(themeOverrides(p, dark)).toEqual({
        common: {
          primaryColor: p.primary,
          primaryColorHover: p.primaryHover,
          primaryColorPressed: p.primaryPressed,
          primaryColorSuppl: p.primary,
          bodyColor: p.page,
          cardColor: p.surface,
          modalColor: p.surface,
          tableColor: p.surface,
          tableHeaderColor: p.surfaceRaised,
          hoverColor: p.surfaceRaised,
          popoverColor: dark ? p.surfaceRaised : p.surface,
          borderColor: p.border,
          dividerColor: p.border,
          textColorBase: p.text,
          textColor1: p.text,
          textColor2: p.text,
          textColor3: p.textSecondary,
          fontFamily:
            '"Inter Variable", Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif',
          fontFamilyMono: '"JetBrains Mono", ui-monospace, SFMono-Regular, monospace',
          fontSize: '14px',
          fontSizeMedium: '14px',
          ...status('success'),
          ...status('warning'),
          ...status('error'),
          ...status('info'),
        },
        Button: {
          textColorPrimary: p.onPrimary,
          textColorHoverPrimary: p.onPrimary,
          textColorPressedPrimary: p.onPrimary,
          textColorFocusPrimary: p.onPrimary,
        },
        Typography: { headerFontSize1: '20px', headerFontWeight: '600' },
        Card: { titleFontSizeMedium: '15px', titleFontWeight: '600' },
        Tag: {
          ...tag('success', 'Success'),
          ...tag('warning', 'Warning'),
          ...tag('error', 'Error'),
          ...tag('info', 'Info'),
        },
      })
    }
  })

  it('draws a status tag in the soft pair, as Naive UI renders it', () => {
    for (const [name, p] of Object.entries(palettes)) {
      const dark = name === 'dark'
      for (const bordered of [true, false]) {
        const wrapper = mount(() =>
          h(
            NConfigProvider,
            { theme: dark ? darkTheme : null, themeOverrides: themeOverrides(p, dark) },
            () => h(NTag, { type: 'warning', bordered }, () => 'Due soon'),
          ),
        )
        // Naive UI passes the tag's colours to its CSS as custom properties on the element.
        const style = wrapper.find('.n-tag').attributes('style') ?? ''
        expect(style.toLowerCase()).toContain(`--n-color: ${p.warning.bg.toLowerCase()}`)
        expect(style.toLowerCase()).toContain(`--n-text-color: ${p.warning.fg.toLowerCase()}`)
        wrapper.unmount()
      }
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

  it('exposes every token, the status backgrounds included, as CSS custom properties', () => {
    for (const p of Object.values(palettes)) {
      expect(themeCssVars(p)).toEqual({
        '--fc-primary': p.primary,
        '--fc-page': p.page,
        '--fc-surface': p.surface,
        '--fc-surface-raised': p.surfaceRaised,
        '--fc-border': p.border,
        '--fc-text': p.text,
        '--fc-text-secondary': p.textSecondary,
        '--fc-font-mono': '"JetBrains Mono", ui-monospace, SFMono-Regular, monospace',
        '--fc-success': p.success.fg,
        '--fc-success-bg': p.success.bg,
        '--fc-warning': p.warning.fg,
        '--fc-warning-bg': p.warning.bg,
        '--fc-error': p.error.fg,
        '--fc-error-bg': p.error.bg,
        '--fc-info': p.info.fg,
        '--fc-info-bg': p.info.bg,
      })
    }
  })
})
