import { afterAll, afterEach, vi } from 'vitest'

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

// A test waits for a page, a lazy chunk or a tooltip: on a machine still busy with the back-end tests that has taken
// longer than `vi.waitFor`'s own limit of 1 second. Still under the test's limit (vitest.config.ts).
const waitFor = vi.waitFor
vi.waitFor = (callback, options) => waitFor(callback, options ?? { timeout: 10_000 })

// Naive UI's message hides itself with a timer that it does not clear when it is unmounted, so a file could end, and its
// window with it, before the timer runs ("window is not defined"). Whatever is still waiting then is stopped.
const timers: ReturnType<typeof setTimeout>[] = []
const startTimer = globalThis.setTimeout
globalThis.setTimeout = Object.assign((...args: Parameters<typeof setTimeout>) => {
  const timer = startTimer(...args)
  timers.push(timer)
  return timer
}, startTimer) as typeof setTimeout
afterAll(() => timers.forEach((timer) => clearTimeout(timer)))

afterEach(() => {
  // Not there in a test file that runs in the node environment (liveBuild.spec.ts, liveBundle.spec.ts).
  globalThis.localStorage?.clear()
})
