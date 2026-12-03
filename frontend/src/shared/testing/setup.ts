import { afterEach, vi } from 'vitest'

import { mediaQueryMatches } from './matchMedia'

// jsdom has no matchMedia, which VueUse uses for breakpoints and prefers-color-scheme.
// Tests decide what matches through mediaQueryMatches.
vi.stubGlobal('matchMedia', (query: string) => ({
  matches: mediaQueryMatches(query),
  media: query,
  onchange: null,
  addEventListener: () => {},
  removeEventListener: () => {},
  addListener: () => {},
  removeListener: () => {},
  dispatchEvent: () => false,
}))

afterEach(() => {
  localStorage.clear()
})
