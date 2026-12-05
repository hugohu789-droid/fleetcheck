import { usePreferredDark } from '@vueuse/core'
import type { GlobalThemeOverrides } from 'naive-ui'
import { defineStore } from 'pinia'
import { computed, ref } from 'vue'

export type ThemePreference = 'system' | 'light' | 'dark'

/**
 * Light or dark theme (NFR-2). Follows the operating system's setting until the user picks Light
 * or Dark in the header's theme menu (System goes back to following it); the pick is remembered in localStorage. Only the preference is
 * stored there, never tokens or other sensitive data.
 */
export const useThemeStore = defineStore(
  'theme',
  () => {
    const preference = ref<ThemePreference>('system')
    const systemPrefersDark = usePreferredDark()

    const isDark = computed(() =>
      preference.value === 'system' ? systemPrefersDark.value : preference.value === 'dark',
    )

    function setDark(dark: boolean) {
      preference.value = dark ? 'dark' : 'light'
    }

    return { preference, isDark, setDark }
  },
  { persist: { pick: ['preference'] } },
)

/**
 * A status colour. `fg` is for status text, icons and solid buttons (Naive UI's status colours);
 * `bg` is the soft background the design system pairs with it: Naive UI's status tags use it
 * (themeOverrides), and it is exposed as `--fc-<status>-bg` for other components. Naive UI's alerts
 * still derive a translucent background from `fg`, with the normal text colour on it.
 */
export interface StatusColour {
  fg: string
  bg: string
}

/**
 * The colour tokens of one theme (docs/design-system.md, section 2.2). The only place in the
 * application code that holds colour values (docs/frontend.md, Statuses and colours).
 */
export interface Palette {
  primary: string
  primaryHover: string
  primaryPressed: string
  /** Text on a primary button. */
  onPrimary: string
  page: string
  surface: string
  surfaceRaised: string
  border: string
  text: string
  textSecondary: string
  success: StatusColour
  warning: StatusColour
  error: StatusColour
  info: StatusColour
}

export const palettes: Record<'light' | 'dark', Palette> = {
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
    // White on #2DD4BF is too faint (about 1.9:1); the page colour reads well on all three states.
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
}

// Bundled from @fontsource (main.ts), so no font CDN; @fontsource-variable/inter registers "Inter Variable".
export const fontFamily =
  '"Inter Variable", Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif'
export const fontFamilyMono = '"JetBrains Mono", ui-monospace, SFMono-Regular, monospace'

const statusKeys = ['success', 'warning', 'error', 'info'] as const

/** The palette as Naive UI theme overrides, laid over Naive UI's own light or dark theme. */
export function themeOverrides(p: Palette, dark: boolean): GlobalThemeOverrides {
  const common: GlobalThemeOverrides['common'] = {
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
    // Popovers float over cards; in dark mode they need the raised surface to stand apart from them.
    popoverColor: dark ? p.surfaceRaised : p.surface,
    borderColor: p.border,
    dividerColor: p.border,
    textColorBase: p.text,
    textColor1: p.text,
    textColor2: p.text,
    textColor3: p.textSecondary,
    fontFamily,
    fontFamilyMono,
    fontSize: '14px',
    fontSizeMedium: '14px',
  }
  // Built by key name, so typed loosely here; the Tag theme takes these string colours.
  const Tag: Record<string, string> = {}
  for (const key of statusKeys) {
    // Status tags draw the design system's soft pair (section 2.2), bordered or not, instead of Naive
    // UI's translucent tint of fg, which falls below 4.5:1 for light warning and success.
    const name = key[0]!.toUpperCase() + key.slice(1)
    Tag[`color${name}`] = p[key].bg
    Tag[`colorBordered${name}`] = p[key].bg
    Tag[`textColor${name}`] = p[key].fg
  }
  for (const key of statusKeys) {
    // One colour per status in every state: the design system has no separate hover shade for them.
    common[`${key}Color`] = p[key].fg
    common[`${key}ColorHover`] = p[key].fg
    common[`${key}ColorPressed`] = p[key].fg
    common[`${key}ColorSuppl`] = p[key].fg
  }
  return {
    common,
    Button: {
      textColorPrimary: p.onPrimary,
      textColorHoverPrimary: p.onPrimary,
      textColorPressedPrimary: p.onPrimary,
      textColorFocusPrimary: p.onPrimary,
    },
    // Page title 20 px / 600 for NH1, as theme.css sets it for a plain h1; card title 15 px / 600.
    Typography: { headerFontSize1: '20px', headerFontWeight: '600' },
    Card: { titleFontSizeMedium: '15px', titleFontWeight: '600' },
    Tag,
  }
}

/**
 * The palette as CSS custom properties, for styles that Naive UI components do not cover. Set on
 * the document root (App.vue), so teleported drawers and popovers see them too.
 */
export function themeCssVars(p: Palette): Record<string, string> {
  const vars: Record<string, string> = {
    '--fc-primary': p.primary,
    '--fc-page': p.page,
    '--fc-surface': p.surface,
    '--fc-surface-raised': p.surfaceRaised,
    '--fc-border': p.border,
    '--fc-text': p.text,
    '--fc-text-secondary': p.textSecondary,
    '--fc-font-mono': fontFamilyMono,
  }
  for (const key of statusKeys) {
    vars[`--fc-${key}`] = p[key].fg
    vars[`--fc-${key}-bg`] = p[key].bg
  }
  return vars
}
