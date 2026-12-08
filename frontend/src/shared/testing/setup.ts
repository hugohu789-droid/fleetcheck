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
  // Not there in a test file that runs in the node environment (liveBuild.spec.ts).
  globalThis.localStorage?.clear()
})
