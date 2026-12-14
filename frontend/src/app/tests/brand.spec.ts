import { readFileSync } from 'node:fs'

import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'

import { createAppI18n } from '@/app/i18n'
import en from '@/app/locales/en'
import { brand } from '@/shared/brand'
import { defaultName } from '@/shared/brandDefaults'
import BrandMark from '@/shared/components/BrandMark.vue'

function texts(node: unknown): string[] {
  return typeof node === 'string' ? [node] : Object.values(node as object).flatMap(texts)
}

// docs/phase-1/rename-map.md: every name a person can see comes from shared/brand.ts.
describe('the brand', () => {
  it('is one name, the default unless the build gives another', () => {
    expect(brand.name).toBe(process.env.VITE_BRAND_NAME || defaultName)
    expect(en.app.name).toBe(brand.name)
  })

  it('leaves the former name in no text', () => {
    expect(texts(en).filter((text) => /fleet-?check/i.test(text))).toEqual([])
  })

  it('links to the public source only', () => {
    expect(brand.sourceUrl).toBe('https://github.com/hugohu789-droid/fleetcheck')
  })

  it('leaves the title and description of the page to the build', () => {
    const page = readFileSync('index.html', 'utf8')
    expect(page).toContain('<title>%BRAND_NAME%</title>')
    expect(page).toContain('content="%BRAND_TAGLINE%"')
    expect(page).not.toMatch(/fleetcheck/i)
  })

  it('reads the name out when the sidebar shows only the dial', () => {
    const global = { plugins: [createAppI18n()] }
    const short = mount(BrandMark, { props: { short: true }, global })
    expect(short.text()).toBe('')
    expect(short.attributes()).toMatchObject({ role: 'img', 'aria-label': brand.name })
    expect(mount(BrandMark, { global }).text()).toBe(brand.name)
    expect(short.find('img').attributes()).toMatchObject({ src: '/favicon.svg', alt: '' })
  })
})
