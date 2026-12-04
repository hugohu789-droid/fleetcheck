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

// Every text colour on every background it is drawn on (docs/design-system.md, section 2.2).
function pairs(p: Palette): [string, string, string][] {
  const statuses = (['success', 'warning', 'error', 'info'] as const).flatMap((s) => [
    [`${s} on its soft background`, p[s].fg, p[s].bg] as [string, string, string],
    [`${s} on surface`, p[s].fg, p.surface] as [string, string, string],
  ])
  return [
    ['text on page', p.text, p.page],
    ['text on surface', p.text, p.surface],
    ['text on raised surface', p.text, p.surfaceRaised],
    ['secondary text on page', p.textSecondary, p.page],
    ['secondary text on surface', p.textSecondary, p.surface],
    ['secondary text on raised surface', p.textSecondary, p.surfaceRaised],
    ['link (primary) on page', p.primary, p.page],
    ['link (primary) on surface', p.primary, p.surface],
    ['primary button text', p.onPrimary, p.primary],
    ['primary button text, hover', p.onPrimary, p.primaryHover],
    ['primary button text, pressed', p.onPrimary, p.primaryPressed],
    ...statuses,
  ]
}

// Text on a solid status button or badge (a solid red needs_review badge, section 2.3): Naive UI draws
// it in its base colour, white in the light theme and black in the dark theme (naive-ui common baseColor).
const solidText = { light: '#FFFFFF', dark: '#000000' } as const

describe('theme contrast (WCAG AA, 4.5:1 for normal text)', () => {
  it('computes known ratios correctly', () => {
    expect(contrast('#FFFFFF', '#000000')).toBeCloseTo(21, 5)
    expect(contrast('#FFFFFF', '#FFFFFF')).toBeCloseTo(1, 5)
    // The weakest pair the design system names: light warning, 4.51.
    expect(contrast('#B45309', '#FEF3C7')).toBeCloseTo(4.51, 2)
  })

  for (const [name, palette] of Object.entries(palettes)) {
    const solid = (['success', 'warning', 'error', 'info'] as const).map(
      (st) =>
        [
          `text on a solid ${st} badge`,
          solidText[name as keyof typeof solidText],
          palette[st].fg,
        ] as [string, string, string],
    )
    it.each([...pairs(palette), ...solid])(`${name}: %s is at least 4.5:1`, (_, fg, bg) => {
      expect(contrast(fg, bg)).toBeGreaterThanOrEqual(4.5)
    })
  }
})
