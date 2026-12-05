// English UI text. Every string shown to users comes from here through vue-i18n (NFR-9),
// so another language is a new file with the same keys.
export default {
  app: {
    name: 'FleetCheck',
  },
  // SPEC 3.3 menu rows, labelled and grouped as docs/design-system.md section 5.
  menu: {
    groups: {
      overview: 'Overview',
      fleet: 'Fleet',
      compliance: 'Compliance',
      integrations: 'Integrations',
      administration: 'Administration',
    },
    dashboard: 'Dashboard',
    todos: 'To-dos',
    announcements: 'Announcements',
    vehicles: 'Vehicles',
    drivers: 'Drivers',
    maintenance: 'Maintenance',
    costs: 'Costs',
    usage: 'Usage',
    classes: 'Vehicle classes',
    rules: 'Compliance rules',
    reports: 'Reports',
    telematics: 'Telematics',
    tenants: 'Organisations',
    users: 'Users and roles',
    logs: 'System logs',
    settings: 'Settings',
    profile: 'Profile',
  },
  pages: {
    comingSoon: {
      title: 'Coming soon',
      body: 'This part of FleetCheck is not built yet.',
      planned: 'Planned for {release}, iteration {iteration}.',
      releases: {
        demo: 'the demo release',
        release2: 'Release 2',
        release3: 'Release 3',
      },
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
  // Role codes from the API (SystemRoles.cs), shown in the user menu.
  roles: {
    super_admin: 'Super Admin',
    org_admin: 'Organisation Admin',
    org_user: 'Organisation User',
  },
  layout: {
    openMenu: 'Open menu',
    collapseMenu: 'Collapse menu',
    expandMenu: 'Expand menu',
    // The context pill for the Super Admin, who belongs to no organisation.
    platform: 'Platform',
    theme: {
      label: 'Theme',
      light: 'Light',
      dark: 'Dark',
      system: 'System',
    },
    mockData: 'Mock data',
    demo: 'Demo',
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
      tooManyAttempts: 'Too many sign-in attempts. Please wait a minute and try again.',
      unreachable: 'FleetCheck could not be reached. Please try again in a moment.',
    },
    // docs/design-system.md 7.1: three short lines on what FleetCheck does, beside the sign-in form.
    brand: {
      rules: 'Works out which rules apply to each vehicle: WoF, CoF, Rego, RUC and more.',
      warnings: 'Warns you before anything falls due.',
      live: 'Shows where every vehicle is, live, from its telematics.',
    },
    demo: {
      title: 'Demo accounts',
      loading: 'Loading the demo accounts…',
      failed: 'The demo accounts could not be loaded.',
      retry: 'Try again',
      selected: 'Selected',
      platform: 'Platform',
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
