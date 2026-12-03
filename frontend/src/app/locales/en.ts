// English UI text. Every string shown to users comes from here through vue-i18n (NFR-9),
// so another language is a new file with the same keys.
export default {
  app: {
    name: 'FleetCheck',
  },
  menu: {
    home: 'Home',
  },
  layout: {
    openMenu: 'Open menu',
    darkMode: 'Dark mode',
    dark: 'Dark',
    light: 'Light',
    mockData: 'Mock data',
  },
  home: {
    title: 'Welcome to FleetCheck',
    intro: 'Fleet compliance, worked out for every vehicle.',
    health: {
      title: 'System status',
      api: 'API',
      database: 'Database',
      version: 'Version',
      ok: 'OK',
      degraded: 'Degraded',
      up: 'Up',
      down: 'Down',
      unreachable: 'The API could not be reached.',
    },
  },
}
