import { describe, expect, it } from 'vitest'

import { createAppRouter } from '@/app/router'
import { safeRedirect } from '@/shared/utils/redirect'

const router = createAppRouter()

describe('safeRedirect', () => {
  it('accepts a page of this app behind sign-in, with its query', () => {
    expect(safeRedirect('/vehicles?page=2', router)).toBe('/vehicles?page=2')
  })

  it.each([
    ['another site', 'https://evil.example/'],
    ['a protocol-relative address', '//evil.example/'],
    ['a backslash, which browsers read as a slash', '/\\evil.example/'],
    ['a tab, which browsers drop (giving //)', '/\t/evil.example/'],
    ['a javascript: URL', 'javascript:alert(1)'],
    ['a relative path', 'vehicles'],
    ['the login page (a loop)', '/login'],
    ['an error page', '/403'],
    ['an unknown page', '/no/such/page'],
  ])('refuses %s', (_, value) => {
    expect(safeRedirect(value, router)).toBeNull()
  })

  it.each([[undefined], [null], [['/vehicles']], [42]])(
    'refuses a value that is not a string (%j)',
    (value) => {
      expect(safeRedirect(value, router)).toBeNull()
    },
  )
})
