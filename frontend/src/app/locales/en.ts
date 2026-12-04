// English UI text. Every string shown to users comes from here through vue-i18n (NFR-9),
// so another language is a new file with the same keys.
export default {
  app: {
    name: 'FleetCheck',
  },
  // SPEC 3.3, one label per menu row.
  menu: {
    dashboard: 'Dashboard',
    todos: 'To-do',
    tenants: 'Organisations and subscriptions',
    vehicles: 'Vehicles',
    drivers: 'Drivers',
    records: 'Maintenance, costs, usage',
    maintenance: 'Maintenance',
    costs: 'Costs',
    usage: 'Usage',
    telematics: 'Telematics devices',
    logs: 'System logs',
    classes: 'Vehicle classes',
    rules: 'Compliance rules',
    announcements: 'Announcements',
    reports: 'Reports',
    users: 'Users and roles',
    settings: 'System settings',
    profile: 'Profile',
  },
  pages: {
    comingSoon: {
      title: 'Coming soon',
      body: 'This part of FleetCheck is not built yet.',
    },
    forbidden: {
      title: 'No access',
      body: 'Your role does not include this page.',
    },
    notFound: {
      title: 'Page not found',
      body: 'There is no page at this address.',
    },
    backToDashboard: 'Back to the dashboard',
  },
  layout: {
    openMenu: 'Open menu',
    darkMode: 'Dark mode',
    dark: 'Dark',
    light: 'Light',
    mockData: 'Mock data',
    signOut: 'Sign out',
    signOutFailed:
      'Sign-out could not reach FleetCheck, so you are still signed in. Please try again.',
  },
  auth: {
    login: {
      title: 'Sign in to FleetCheck',
      email: 'Email',
      password: 'Password',
      signIn: 'Sign in',
      emailRequired: 'Enter your email.',
      passwordRequired: 'Enter your password.',
      tooLong: 'At most {max} characters.',
      wakeUp:
        'This demo sleeps when nobody is using it. The first request may take up to 20 seconds while it wakes up.',
      wrongCredentials: 'The email or password is not correct.',
      unreachable: 'FleetCheck could not be reached. Please try again in a moment.',
    },
    demo: {
      title: 'Demo accounts',
      loading: 'Loading the demo accounts…',
      failed: 'The demo accounts could not be loaded.',
      retry: 'Try again',
      selected: 'Selected',
      platform: 'All organisations',
      signIn: 'Sign in',
      signInAs: 'Sign in as {name}',
    },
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
