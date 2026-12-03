// Screen and colour-scheme state the matchMedia stub reports. Defaults: desktop, light system theme.
const state = { width: 1280, prefersDark: false }

export function setViewport(width: number) {
  state.width = width
}

export function setSystemPrefersDark(dark: boolean) {
  state.prefersDark = dark
}

export function resetMedia() {
  state.width = 1280
  state.prefersDark = false
}

export function mediaQueryMatches(query: string): boolean {
  if (query.includes('prefers-color-scheme: dark')) return state.prefersDark
  const min = /min-width:\s*([\d.]+)px/.exec(query)
  if (min) return state.width >= Number(min[1])
  const max = /max-width:\s*([\d.]+)px/.exec(query)
  if (max) return state.width <= Number(max[1])
  return false
}
