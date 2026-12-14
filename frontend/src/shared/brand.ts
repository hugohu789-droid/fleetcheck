import { tagline } from './brandDefaults'

/**
 * The product's name and links, in one place: every text (app/locales) and the footer read them here, and the build
 * writes the same name into the page's title. `VITE_BRAND_NAME` and `VITE_CONTACT_EMAIL` at build time change them with
 * no change of code; vite.config.ts puts the values in, so a build under another name does not carry the defaults.
 * Technical names (repository, cookie, demo sign-ins) stay `fleetcheck`. docs/phase-1/rename-map.md has the steps.
 */
export const brand = {
  name: import.meta.env.VITE_BRAND_NAME,
  tagline,
  contactEmail: import.meta.env.VITE_CONTACT_EMAIL,
  sourceUrl: 'https://github.com/hugohu789-droid/fleetcheck',
}
