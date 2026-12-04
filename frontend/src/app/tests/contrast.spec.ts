import { describe, expect, it } from 'vitest'

import { palettes, type Palette } from '@/app/theme'

// WCAG 2.2 relative luminance and contrast ratio (https://www.w3.org/TR/WCAG22/#dfn-contrast-ratio).
function luminance(hex: string) {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4
  }) as [number, number, number]
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}

function contrast(a: string, b: string) {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x) as [number, number]
  return (hi + 0.05) / (lo + 0.05)
}

const statusKeys = ['success', 'warning', 'error', 'info'] as const
type Pair = [string, string, string]

// Each text colour the palette sets, on each background colour the palette sets for it: page,
// surface and raised surface (table headers, row hover, and the dark theme's popovers).
function pairs(p: Palette): Pair[] {
  const backgrounds: [string, string][] = [
    ['page', p.page],
    ['surface', p.surface],
    ['raised surface', p.surfaceRaised],
  ]
  const texts: [string, string][] = [
    ['text', p.text],
    ['secondary text', p.textSecondary],
    ['link (primary)', p.primary],
    ...statusKeys.map((s): [string, string] => [`${s} text`, p[s].fg]),
  ]
  return [
    ...texts.flatMap(([t, fg]) => backgrounds.map(([b, bg]): Pair => [`${t} on ${b}`, fg, bg])),
    ['primary button text', p.onPrimary, p.primary],
    ['primary button text, hover', p.onPrimary, p.primaryHover],
    ['primary button text, pressed', p.onPrimary, p.primaryPressed],
    // The design system's soft status pairs (section 2.2), exposed as --fc-*-bg for StatusTag (I2).
    // Naive UI's own tags and alerts do not use them: they derive a translucent background from fg.
    ...statusKeys.map((s): Pair => [`${s} text on its soft background`, p[s].fg, p[s].bg]),
  ]
}

// Text on a solid status button (NButton type="error" and so on) is Naive UI's baseColor: #FFF in
// its light theme, #000 in its dark theme (naive-ui _styles/common, button/styles textColorError).
// NBadge is different: it hard-codes #FFF in both themes, which is below 4.5:1 on the dark status
// colours, so a solid badge in the dark theme (needs_review, section 2.3, I2) needs its own text colour.
const solidButtonText = { light: '#FFFFFF', dark: '#000000' } as const

describe('theme contrast (WCAG AA, 4.5:1 for normal text)', () => {
  it('computes known ratios correctly', () => {
    expect(contrast('#FFFFFF', '#000000')).toBeCloseTo(21, 5)
    expect(contrast('#FFFFFF', '#FFFFFF')).toBeCloseTo(1, 5)
    // The weakest pair the design system names: light warning, 4.51.
    expect(contrast('#B45309', '#FEF3C7')).toBeCloseTo(4.51, 2)
  })

  for (const [name, palette] of Object.entries(palettes)) {
    const solid = statusKeys.map((st): Pair => [
      `text on a solid ${st} button`,
      solidButtonText[name as keyof typeof solidButtonText],
      palette[st].fg,
    ])
    it.each([...pairs(palette), ...solid])(`${name}: %s is at least 4.5:1`, (_, fg, bg) => {
      expect(contrast(fg, bg)).toBeGreaterThanOrEqual(4.5)
    })
  }
})
