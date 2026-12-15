import { expect, test, type Page } from '@playwright/test'

// Each changed screen, light and dark, at 1440 px and 360 px (docs/design-system.md, section 8).
const widths = [
  { width: 1440, height: 900 },
  { width: 360, height: 780 },
]
const schemes = ['light', 'dark'] as const

async function capture(page: Page, name: string) {
  // Bundled fonts load after the first paint; wait for them so the shot shows Inter, not a fallback.
  await page.evaluate(() => document.fonts.ready)
  // A dialog or drawer still opening is transparent or partly outside the window; `animations: 'disabled'` below does
  // not finish it, since Vue removes these classes itself.
  await expect(page.locator('[class*="transition-enter"]')).toHaveCount(0)
  // NFR-1 and design-system section 8: no sideways scrolling, at 360 px too. Naive UI's layout clips
  // what is too wide instead of scrolling, so the document never scrolls: check instead that nothing
  // visible reaches past the right edge of the window, which would be cut off or scroll.
  const tooWide = await page.evaluate(() =>
    [...document.querySelectorAll<HTMLElement>('body *')]
      .filter((el) => {
        const box = el.getBoundingClientRect()
        return box.width > 0 && box.height > 0 && box.right > window.innerWidth + 0.5
      })
      .map((el) => `${el.tagName.toLowerCase()}.${el.className}`),
  )
  expect(tooWide, `${name} is wider than the window`).toEqual([])
  // Drawers, dropdowns and the sidebar collapse animate; finish them so the shot shows the end state.
  await page.screenshot({
    path: `screenshots/out/${name}.png`,
    fullPage: true,
    animations: 'disabled',
  })
}

// The mock-only Super Admin (SPEC 6.3), signed in with the form; the demo cards are organisation users.
// Its details are read from the mock module in the page (served by the Vite dev server), so they are
// written in one place only.
async function signInAsSuperAdmin(page: Page) {
  await page.goto('/login')
  // The page fills the form with the first demo account once the list loads, if the email box is still
  // empty. Typing before then raced it, and the two addresses ran together; wait for the list first.
  await expect(page.locator('[data-test="demo-sign-in"]')).toHaveCount(4)
  const account = await page.evaluate(async () => {
    // A URL the browser loads, not a module of this test, so a string the type checker does not follow.
    const url = '/src/mocks/auth.ts'
    const auth = (await import(/* @vite-ignore */ url)) as {
      mockSuperAdmin: { email: string }
      mockDemoPassword: string
    }
    return { email: auth.mockSuperAdmin.email, password: auth.mockDemoPassword }
  })
  await page.locator('input[type="email"]').fill(account.email)
  await page.locator('input[type="password"]').fill(account.password)
  await page.locator('form button[type="submit"]').click()
  await page.waitForURL('/')
}

// The dashboard and To-dos pages are built against the real API (Demo v1) and have no mock handler, so their calls
// are answered here, at the browser context, which also sees what MSW's service worker passes through. Long plates
// and titles, so the 360 px check meets the widest content.
const vehicleId = '01937000-0000-7000-8000-000000000001'
// The organisations the Super Admin's screens show: the API answers through these routes, since the screens
// use the real API and mock mode has no sample organisations.
const screenOrganisations = [
  ['FC-0001', 'Kauri Freight', 'active'],
  ['FC-0002', 'Harbour Rentals', 'active'],
  ['FC-0003', 'Bay of Plenty Buses', 'trial'],
  ['FC-0004', 'Wellington Electrical', 'suspended'],
].map(([code, tradingName, status], i) => ({
  id: `00000000-0000-7000-9000-00000000000${i + 1}`,
  code: code!,
  tradingName: tradingName!,
  legalName: `${tradingName} Limited`,
  nzbn: '9429041234567',
  gstNumber: null,
  jurisdictionCode: 'NZ',
  timeZone: 'Pacific/Auckland',
  currency: 'NZD',
  status: status!,
  internalNotes: null,
  primaryContact: { name: 'Aroha Ngata', email: 'aroha@example.com', phone: null },
  billingEmail: 'accounts@example.com',
  physicalAddress: {
    line1: '12 Queen Street',
    line2: null,
    city: 'Auckland',
    region: 'Auckland',
    postcode: '1010',
    country: 'NZ',
  },
  postalAddress: null,
  maxFileSizeMb: 1,
  rowVersion: 1,
}))

async function answerOrganisations(page: Page) {
  await page.context().route('**/api/platform/organisations**', (route) => {
    const url = new URL(route.request().url())
    const one = screenOrganisations.find((o) => url.pathname.endsWith(o.id))
    if (one) return route.fulfill({ json: one })
    if (url.pathname.endsWith('/users')) {
      return route.fulfill({
        json: { items: screenUsers, total: screenUsers.length, page: 1, pageSize: 20 },
      })
    }
    const sort = url.searchParams.get('sort') ?? 'code'
    const field = sort.replace('-', '') === 'tradingName' ? 'tradingName' : 'code'
    const items = [...screenOrganisations]
      .sort((a, b) => a[field].localeCompare(b[field]) * (sort.startsWith('-') ? -1 : 1))
      .map((o) => ({
        id: o.id,
        code: o.code,
        tradingName: o.tradingName,
        status: o.status,
        jurisdictionCode: o.jurisdictionCode,
        activeUserCount: 3,
        userLimit: null,
        subscriptionEndDate: null,
      }))
    return route.fulfill({ json: { items, total: items.length, page: 1, pageSize: 20 } })
  })
}

// The catalogue as the API answers it (specs/roles-and-permissions.md, 3.5), a part of it.
const fn = (code: string, name: string, requires: string | null = null, adminOnly = false) => ({
  code,
  name,
  scope: 'organisation',
  requires,
  adminOnly,
  needsAllVehicles: code === 'vehicle:write' || code === 'vehicle:assign',
})
const screenPermissions = [
  { key: 'dashboard', functions: [fn('dashboard:read', "See the dashboard for the user's role")] },
  {
    key: 'vehicles',
    functions: [
      fn('vehicle:read', 'See vehicles and their compliance'),
      fn(
        'vehicle:write',
        'Create, edit and archive vehicles, including vehicle facts',
        'vehicle:read',
      ),
      fn(
        'vehicle_record:write',
        'Add compliance records and odometer readings to vehicles',
        'vehicle:read',
      ),
      fn('vehicle:assign', 'Assign vehicles to drivers and end assignments', 'vehicle:read'),
      fn('vehicle:return', 'Return a vehicle assigned to oneself', 'vehicle:read'),
    ],
  },
  {
    key: 'costs',
    functions: [fn('cost:read', 'See costs'), fn('cost:write', 'Add and edit costs', 'cost:read')],
  },
  {
    key: 'users',
    functions: [
      fn('user:read', "See the organisation's users"),
      fn(
        'user:write',
        "Create and edit the organisation's users and their roles",
        'user:read',
        true,
      ),
    ],
  },
  {
    key: 'roles',
    functions: [
      fn('role:read', "See the organisation's roles"),
      fn('role:write', "Create and edit the organisation's roles", 'role:read', true),
    ],
  },
]
const screenRoles = [
  ['org_admin', 'Organisation Admin', 2],
  ['org_user', 'Organisation User', 1],
  ['driver', 'Driver', 3],
  ['custom_1', 'Weekend yard and workshop supervisors, Auckland', 0],
].map(([code, name, activeUserCount], i) => ({
  id: `01937000-0000-7000-8000-0000000003${String(i).padStart(2, '0')}`,
  code: code as string,
  name: name as string,
  templateCode: code === 'custom_1' ? null : code,
  vehicleScope: code === 'driver' ? 'assigned' : 'all',
  status: code !== 'custom_1' ? 'active' : 'disabled',
  isProtected: i === 0,
  isLocked: false,
  activeUserCount,
  permissions:
    i === 0
      ? screenPermissions.flatMap((m) => m.functions.map((f) => f.code))
      : ['dashboard:read', 'vehicle:read', 'vehicle_record:write', 'cost:read', 'cost:write'],
  rowVersion: 1,
}))

// Roles and templates have the fields their pages read in common, so one answer serves both.
async function answerRoles(page: Page) {
  await page.context().route(
    (url) => url.pathname === '/api/permissions',
    (route) => route.fulfill({ json: screenPermissions }),
  )
  await page.context().route(
    (url) => /^\/api\/(roles|platform\/role-templates)(\/|$)/.test(url.pathname),
    (route) => {
      const last = new URL(route.request().url()).pathname.split('/').pop()
      return route.fulfill({ json: screenRoles.find((role) => role.id === last) ?? screenRoles })
    },
  )
}

// The Org Admin's users (specs/users.md), answered at the browser context like the organisations: the page uses
// the real API. A long name and email, so the 360 px check meets the widest content.
const screenUsers = [
  ['Olivia Admin', 'orgadmin.a@demo.fleetcheck.test', ['org_admin'], 'active', true],
  ['Oscar User', 'orguser.a@demo.fleetcheck.test', ['org_user'], 'active', true],
  [
    'Wiremu Te Rangi-Hēnare',
    'wiremu.terangi-henare@kauri-freight-and-logistics.example',
    ['org_admin', 'org_user'],
    'active',
    false,
  ],
  ['Dana Former', 'dana@kauri.example', ['org_user'], 'disabled', false],
].map(([displayName, email, roles, status, isShared], i) => ({
  id: `01937000-0000-7000-8000-0000000001${String(i).padStart(2, '0')}`,
  email,
  displayName,
  phone: null,
  jobTitle: i === 2 ? 'Operations manager' : null,
  status,
  roles: (roles as string[]).map((code) => ({
    id: screenRoles.find((role) => role.code === code)!.id,
    code,
    name: screenRoles.find((role) => role.code === code)!.name,
  })),
  isShared,
  mustChangePassword: false,
  lastSignedInAt: i === 3 ? null : '2026-12-11T20:30:00Z',
  disabledAt: status === 'disabled' ? '2026-12-01T00:00:00Z' : null,
  rowVersion: 1,
}))

async function answerUsers(page: Page) {
  // By path: a glob such as **/api/users** also matches the page's own module, src/modules/users/api/users.ts.
  await page.context().route(
    (url) => url.pathname.startsWith('/api/users'),
    (route) =>
      route.fulfill({
        json: { items: screenUsers, total: screenUsers.length, page: 1, pageSize: 20 },
      }),
  )
}

// Drivers and a vehicle with its drivers (specs/vehicles.md, "Drivers and assignments"). A long name, so the 360 px
// check meets the widest content.
const screenDriver = (
  n: number,
  name: string,
  user: string | null,
  vehicles: number,
  expiresOn: string | null,
  status: string,
) => ({
  id: `01937000-0000-7000-8000-0000000004${String(n).padStart(2, '0')}`,
  name,
  status: 'active',
  user: user ? { id: screenUsers[1]!.id, displayName: user } : null,
  currentVehicleCount: vehicles,
  licence: { expiresOn, status },
  rowVersion: 1,
})
const screenDrivers = [
  screenDriver(1, 'Jack Wilson', null, 1, '2027-02-05', 'due_soon'),
  screenDriver(2, 'Oscar User', 'Oscar User', 1, '2026-12-02', 'overdue'),
  screenDriver(3, 'Wiremu Te Rangi-Hēnare of the Weekend Yard', null, 0, null, 'none'),
]
const screenAssignment = (
  n: number,
  driver: number,
  startDate: string,
  endDate: string | null,
) => ({
  id: `01937000-0000-7000-8000-0000000005${String(n).padStart(2, '0')}`,
  vehicle: { id: vehicleId, plate: 'KFT1019' },
  driver: {
    id: screenDrivers[driver]!.id,
    name: screenDrivers[driver]!.name,
    licenceExpired: screenDrivers[driver]!.licence.status === 'overdue',
  },
  startDate,
  endDate,
  assignedBy: { id: '01937000-0000-7000-8000-000000000602', displayName: 'Olivia Admin' },
  assignedAt: `${startDate}T20:05:07Z`,
  endedAt: endDate ? `${endDate}T03:30:45Z` : null,
  endedBy: endDate
    ? { id: '01937000-0000-7000-8000-000000000601', displayName: 'Oscar User' }
    : null,
})
const screenAssignments = [
  screenAssignment(1, 1, '2026-11-03', null),
  screenAssignment(2, 2, '2026-08-01', '2026-10-31'),
]
const screenVehicle = {
  id: vehicleId,
  plate: 'KFT1019',
  make: 'Isuzu',
  model: 'FVR 1000',
  year: 2019,
  jurisdictionCode: 'NZ',
  operationalStatus: 'in_service',
  complianceStatus: 'ok',
  reviewStatus: 'none',
  notRoadLegal: false,
  nextDue: null,
  nextDueDistance: null,
  assignedDrivers: [screenAssignments[0]!.driver],
  assignedToMe: true,
  mainPhotoId: null,
  photos: [],
  vin: 'JALFVR34L70000012',
  use: 'commercial',
  gvmKg: 15000,
  fuelType: 'diesel',
  firstRegisteredNz: '2019-03-14',
  firstRegisteredAnywhere: null,
  odometer: {
    id: '01937000-0000-7000-8000-000000000711',
    readingKm: 409500,
    source: 'manual',
    recordedAt: '2026-12-11T01:00:00Z',
    addedBy: null,
  },
  dueItems: [],
  records: [
    {
      id: '01937000-0000-7000-8000-000000000702',
      obligationCode: 'cof',
      issuedOn: '2026-12-11',
      expiryDate: null,
      endOdometerKm: null,
      certificateNumber: 'COF-20977',
      notes: null,
      result: 'failed',
      failureReason: 'Worn front tyres; left brake light out',
      placeName: 'VTNZ Albany',
      placeAddress: '12 Paul Matthews Road, Rosedale',
      odometerKm: 409500,
      addedBy: { id: '01937000-0000-7000-8000-000000000601', displayName: 'Oscar User' },
      addedAt: '2026-12-11T20:05:07Z',
      amount: 189.5,
      currency: 'NZD',
      canAddCost: false,
      files: [],
    },
    {
      id: '01937000-0000-7000-8000-000000000701',
      obligationCode: 'cof',
      issuedOn: '2026-06-02',
      expiryDate: '2027-01-05',
      endOdometerKm: null,
      certificateNumber: 'COF-20431',
      notes: null,
      result: 'passed',
      failureReason: null,
      placeName: 'VTNZ Albany',
      placeAddress: '12 Paul Matthews Road, Rosedale',
      odometerKm: null,
      addedBy: null,
      addedAt: '2026-12-11T20:05:07Z',
      amount: null,
      currency: null,
      canAddCost: true,
      files: [],
    },
  ],
  odometerReadings: [
    {
      id: '01937000-0000-7000-8000-000000000711',
      readingKm: 409500,
      source: 'manual',
      recordedAt: '2026-12-11T01:00:00Z',
      addedBy: { id: '01937000-0000-7000-8000-000000000601', displayName: 'Oscar User' },
    },
  ],
  myAssignmentId: screenAssignments[0]!.id,
  nextServiceDate: '2027-06-11',
  nextServiceKm: 429500,
  rowVersion: 1,
}

// The vehicle log (specs/maintenance-and-usage.md, "Vehicle log", task 2).
const screenEntry = (
  n: number,
  type: string,
  date: string,
  amount: number | null,
  own: object,
) => ({
  id: `01937000-0000-7000-8000-0000000008${String(n).padStart(2, '0')}`,
  vehicle: { id: vehicleId, plate: 'KFT1019' },
  type,
  date,
  amount,
  gstAmount: null,
  currency: 'NZD',
  paymentMethod: 'company',
  supplier: null,
  odometerKm: null,
  notes: null,
  litres: null,
  isFullTank: null,
  kwh: null,
  chargingPlace: null,
  description: null,
  nextServiceDate: null,
  nextServiceKm: null,
  title: null,
  obligationCode: null,
  addedBy: { id: '01937000-0000-7000-8000-000000000601', displayName: 'Oscar User' },
  addedAt: '2026-12-11T20:05:07Z',
  canChange: true,
  files: [] as object[],
  rowVersion: 1,
  ...own,
})
const screenEntries = [
  screenEntry(1, 'fuel', '2026-12-12', 312.4, {
    litres: 168.25,
    isFullTank: true,
    odometerKm: 409500,
    supplier: 'BP Connect Albany',
    paymentMethod: 'personal',
    files: [
      {
        id: '01937000-0000-7000-8000-000000000901',
        fileName: 'fuel-receipt.jpg',
        contentType: 'image/jpeg',
        size: 412000,
      },
    ],
  }),
  screenEntry(2, 'compliance', '2026-12-11', 189.5, {
    obligationCode: 'cof',
    supplier: 'VTNZ Albany',
  }),
  screenEntry(3, 'service', '2026-12-11', 1284.75, {
    description: 'Engine oil, oil and fuel filters, greased the chassis and checked the brakes',
    supplier: 'North Harbour Truck and Trailer Servicing Limited',
    odometerKm: 409500,
    nextServiceDate: '2027-06-11',
    nextServiceKm: 429500,
    notes: 'Rear left brake pad at 4 mm; look again at the next service.',
    addedBy: { id: '01937000-0000-7000-8000-000000000602', displayName: 'Olivia Admin' },
    addedAt: '2026-12-11T20:05:07Z',
    canChange: false,
  }),
]

/** Receipts and photos as in the local deployment; mock mode has them off, as the live site. */
async function turnFilesOn(page: Page) {
  await page.context().route('**/api/files/*', (route) =>
    route.fulfill({
      contentType: 'image/svg+xml',
      body: `<svg xmlns="http://www.w3.org/2000/svg" width="300" height="400" font-family="monospace">
        <rect width="300" height="400" fill="white"/><text x="40" y="60" font-size="20">BP Connect Albany</text>
        <text x="40" y="120">Diesel 168.25 L</text><text x="40" y="150">Total $312.40</text></svg>`,
    }),
  )
  await page.evaluate(() => {
    const root = document.querySelector('#app') as unknown as {
      __vue_app__: {
        config: {
          globalProperties: { $pinia: { state: { value: { auth: { user: object } } } } }
        }
      }
    }
    Object.assign(root.__vue_app__.config.globalProperties.$pinia.state.value.auth.user, {
      filesEnabled: true,
    })
  })
}

// Vehicle photos (specs/vehicles.md, "Vehicle photos"): drawn trucks, each of its own colour and shape.
const screenPhotos = [1, 2, 3, 4].map((n) => ({
  id: `01937000-0000-7000-8000-00000000090${n}`,
  fileName: `truck-${n}.jpg`,
  contentType: 'image/jpeg',
  size: 640_000,
}))
async function answerVehiclePhotos(page: Page) {
  await page.context().route('**/api/files/*', (route) => {
    const n = Number(new URL(route.request().url()).pathname.slice(-1))
    const colour = ['#0F766E', '#B45309', '#1D4ED8', '#7C3AED'][n - 1]
    const [width, height] = n === 3 ? [900, 1200] : [1600, 1000]
    return route.fulfill({
      contentType: 'image/svg+xml',
      body: `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}">
        <rect width="100%" height="60%" fill="#BAE6FD"/><rect y="60%" width="100%" height="40%" fill="#94A3B8"/>
        <g transform="translate(${width / 2 - 350} ${height * 0.6 - 260})">
          <rect width="480" height="300" rx="12" fill="white"/><rect y="200" width="480" height="40" fill="${colour}"/>
          <path d="M500 90h120l80 110v100H500z" fill="${colour}"/><path d="M520 110h90l50 80H520z" fill="#E0F2FE"/>
          <circle cx="110" cy="310" r="50" fill="#1E293B"/><circle cx="590" cy="310" r="50" fill="#1E293B"/>
        </g></svg>`,
    })
  })
  const withPhotos = { ...screenVehicle, mainPhotoId: screenPhotos[0]!.id, photos: screenPhotos }
  await page.context().route(/\/api\/vehicles(\?|$)/, (route) =>
    route.fulfill({
      json: {
        items: [
          withPhotos,
          { ...screenVehicle, id: `${vehicleId.slice(0, -1)}2`, plate: 'KFT102', model: 'NPR 300' },
          {
            ...screenVehicle,
            id: `${vehicleId.slice(0, -1)}3`,
            plate: 'KFT103',
            make: 'Toyota',
            model: 'Hiace',
            mainPhotoId: screenPhotos[1]!.id,
          },
        ],
        total: 3,
        page: 1,
        pageSize: 20,
      },
    }),
  )
  await page
    .context()
    .route(`**/api/vehicles/${vehicleId}`, (route) => route.fulfill({ json: withPhotos }))
}

async function answerDriversAndVehicles(page: Page) {
  await page.context().route('**/api/log-entries?*', (route) => {
    const menu = new URL(route.request().url()).searchParams.get('menu')
    const items = screenEntries.filter((e) => menu !== 'maintenance' || e.type === 'service')
    return route.fulfill({
      json: {
        items,
        total: items.length,
        page: 1,
        pageSize: 20,
        totalAmount: items.reduce((sum, e) => sum + (e.amount ?? 0), 0),
        currency: 'NZD',
      },
    })
  })
  const list = (items: unknown[]) => ({ items, total: items.length, page: 1, pageSize: 20 })
  await page.context().route(
    (url) => /^\/api\/(drivers|vehicles)(\/|$)/.test(url.pathname),
    (route) => {
      const path = new URL(route.request().url()).pathname
      if (path === '/api/drivers') return route.fulfill({ json: list(screenDrivers) })
      if (path === '/api/vehicles') return route.fulfill({ json: list([screenVehicle]) })
      if (path.endsWith('/assignments')) return route.fulfill({ json: screenAssignments })
      if (path.startsWith('/api/vehicles/')) return route.fulfill({ json: screenVehicle })
      const driver = screenDrivers.find((d) => path.endsWith(d.id))!
      return route.fulfill({
        json: {
          ...driver,
          assignments: screenAssignments.filter((a) => a.driver.id === driver.id),
        },
      })
    },
  )
}

async function answerDashboardAndTodos(page: Page) {
  await page.context().route('**/api/dashboard', (route) =>
    route.fulfill({
      json: {
        complianceCounts: { ok: 12, dueSoon: 3, overdue: 2, unknown: 1 },
        notRoadLegalCount: 1,
        driverLicences: { overdue: 1, dueSoon: 2 },
        dueByObligation: [
          { obligationCode: 'rego', obligationName: 'Registration', dueSoon: 1, overdue: 1 },
          { obligationCode: 'wof', obligationName: 'Warrant of Fitness', dueSoon: 2, overdue: 0 },
          {
            obligationCode: 'cof',
            obligationName: 'Certificate of Fitness',
            dueSoon: 0,
            overdue: 0,
          },
          { obligationCode: 'ruc', obligationName: 'Road user charges', dueSoon: 0, overdue: 1 },
        ],
        next30Days: [
          {
            date: '2026-12-01',
            vehicleId,
            plate: 'KFT1019',
            obligationName: 'Registration',
            status: 'overdue',
          },
          {
            date: '2027-01-05',
            vehicleId,
            plate: 'KFT1019',
            obligationName: 'Certificate of Fitness',
            status: 'due_soon',
          },
        ],
      },
    }),
  )
  await page.context().route('**/api/todos?*', (route) =>
    route.fulfill({
      json: {
        items: [
          {
            id: '01937000-0000-7000-8000-0000000000a1',
            title: 'Certificate of Fitness due 5 January 2027 for KFT1019',
            source: 'due_item',
            priority: 'high',
            status: 'open',
            dueDate: '2027-01-05',
            vehicle: { id: vehicleId, plate: 'KFT1019', assignedToMe: false },
            driver: null,
            assignee: null,
            completedBy: null,
            completedAt: null,
            rowVersion: 7,
          },
          {
            id: '01937000-0000-7000-8000-0000000000a2',
            title: 'Driver licence of Wiremu Te Rangi-Hēnare expires on 5 February 2027',
            source: 'driver_licence',
            priority: 'normal',
            status: 'open',
            dueDate: '2027-02-05',
            vehicle: null,
            driver: {
              id: '01937000-0000-7000-8000-000000000403',
              name: 'Wiremu Te Rangi-Hēnare',
              isMe: false,
            },
            assignee: null,
            completedBy: null,
            completedAt: null,
            rowVersion: 7,
          },
        ],
        total: 2,
        page: 1,
        pageSize: 20,
      },
    }),
  )
}

for (const colorScheme of schemes) {
  for (const viewport of widths) {
    test.describe(`${colorScheme} ${viewport.width}`, () => {
      // The theme follows the system setting until the user picks one, so the emulated scheme decides it.
      test.use({ colorScheme, viewport })
      const suffix = `${colorScheme}-${viewport.width}`

      test('sign-in and dashboard', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await page.goto('/login')
        const demoCards = page.locator('[data-test="demo-sign-in"]')
        await expect(demoCards).toHaveCount(4)
        await capture(page, `login-${suffix}`)

        await demoCards.first().click()
        await page.waitForURL('/')
        await expect(page.locator('[data-test="dashboard-card-overdue"]')).toBeVisible()
        await expect(page.locator('[data-test="dashboard-todos"]')).toContainText('KFT1019')
        await capture(page, `dashboard-${suffix}`)

        // The user menu, open.
        await page.locator('[data-test="user-menu"]').click()
        await expect(page.locator('[data-test="sign-out"]')).toBeVisible()
        await capture(page, `user-menu-${suffix}`)
        await page.keyboard.press('Escape')
        await expect(page.locator('[data-test="sign-out"]')).toHaveCount(0)

        // Below 1024 px the menu is a drawer; from 1024 px the sidebar also collapses to icons.
        const compact = viewport.width < 1024
        if (compact) {
          await page.locator('[data-test="open-menu"]').click()
          await expect(page.locator('.n-drawer')).toBeVisible()
          await capture(page, `menu-drawer-${suffix}`)
        } else {
          await page.locator('[data-test="collapse"]').click()
          await expect(page.locator('.n-menu--collapsed')).toBeVisible()
          // Collapsed, each entry names itself in a tooltip (section 4.1).
          await page.getByRole('menuitem', { name: 'Vehicles' }).hover()
          await expect(page.locator('.n-tooltip')).toHaveText('Vehicles')
          await capture(page, `sidebar-collapsed-${suffix}`)
          // The keyboard reaches the collapsed entry and sees where it is (NFR-4).
          const vehicles = page.getByRole('link', { name: 'Vehicles' })
          for (
            let i = 0;
            i < 40 && !(await vehicles.evaluate((a) => a === document.activeElement));
            i++
          ) {
            await page.keyboard.press('Tab')
          }
          await expect(vehicles).toBeFocused()
          await expect(vehicles).toBeVisible()
          await expect(vehicles).toHaveCSS('outline-style', 'solid')
          // An icon in the menu's colour, not a link's blue.
          expect(
            await vehicles.evaluate(
              (a) => getComputedStyle(a).color === getComputedStyle(a.parentElement!).color,
            ),
          ).toBe(true)
          await page.locator('[data-test="collapse"]').click()
          await expect(page.locator('[data-test="context"]')).toBeVisible()
        }

        // Not page.goto: a reload ends the mock session, which lives in the page's memory. Usage is still planned
        // (Release 2, I7) and so not in the menu; its address still opens the Coming soon page.
        if (compact) await page.keyboard.press('Escape')
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await page.evaluate(() => {
          history.pushState({}, '', '/usage')
          dispatchEvent(new PopStateEvent('popstate'))
        })
        await expect(page.locator('[data-test="coming-soon"]')).toBeVisible()
        await capture(page, `coming-soon-${suffix}`)
      })

      test('to-dos', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await page.goto('/login')
        await page.locator('[data-test="demo-sign-in"]').first().click()
        await page.waitForURL('/')
        // Through the dashboard's link: a reload would end the mock session.
        await page.locator('[data-test="dashboard-all-todos"]').click()
        await page.waitForURL('/todos')
        await expect(page.locator('[data-test="todo-done"]')).toHaveCount(2)
        await capture(page, `todos-${suffix}`)
      })

      test('profile', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await page.goto('/login')
        await page.locator('[data-test="demo-sign-in"]').first().click()
        await page.waitForURL('/')
        // Through the user menu: a reload would end the mock session.
        await page.locator('[data-test="user-menu"]').click()
        await page.locator('[data-test="profile"]').click()
        await page.waitForURL('/profile')
        // Every mock account is shared (FR-A4), so the page says why it offers no password change.
        await expect(page.locator('[data-test="profile-shared"]')).toBeVisible()
        await capture(page, `profile-${suffix}`)
      })

      test('a long name in the header', async ({ page }) => {
        // A name that fits at no width: it must end in an ellipsis, not reach past the window (capture checks that).
        await signInAsSuperAdmin(page)
        await expect(page.locator('[data-test="user-name"]')).toHaveText('Mock Super Admin')
        const cut = await page.locator('[data-test="user-name"]').evaluate((name) => {
          name.textContent = 'Wilhelmina Aroha Featherstonehaugh-Cholmondeley '.repeat(4)
          return name.scrollWidth > name.clientWidth
        })
        expect(cut).toBe(true)
        await capture(page, `long-name-${suffix}`)
      })

      test('organisation page', async ({ page }) => {
        await answerOrganisations(page)
        await signInAsSuperAdmin(page)
        if (viewport.width < 1024) {
          await page.locator('[data-test="open-menu"]').click()
        }
        await page.getByRole('menuitem', { name: 'Organisations' }).click()
        await page.waitForURL('/tenants')
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        // Through the list's link, not page.goto: a reload ends the mock session.
        await page
          .locator('[data-test="organisation-link"]', { hasText: 'Harbour Rentals' })
          .click()
        const users = page.locator('[data-test="organisation-users"]')
        await expect(users).toContainText('Dana Former')
        await capture(page, `organisation-${suffix}`)
        await users.scrollIntoViewIfNeeded()
        await capture(page, `organisation-users-${suffix}`)

        await page.locator('[data-test="add-admin"]').click()
        await expect(page.locator('[data-test="user-email"]')).toBeVisible()
        await expect(page.locator('.n-drawer')).not.toHaveClass(/transition-enter/)
        await capture(page, `organisation-add-admin-${suffix}`)
        await page.keyboard.press('Escape')
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await turnFilesOn(page)
        await page.locator('[data-test="edit-organisation"]').click()
        await page.locator('[data-test="max-file-size"]').scrollIntoViewIfNeeded()
        await expect(page.locator('.n-drawer')).not.toHaveClass(/transition-enter/)
        await capture(page, `organisation-size-limit-${suffix}`)
      })

      test('users', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await answerUsers(page)
        await answerRoles(page)
        await page.goto('/login')
        await page.locator('[data-test="demo-sign-in"]').first().click()
        await page.waitForURL('/')
        if (viewport.width < 1024) {
          await page.locator('[data-test="open-menu"]').click()
        }
        // Through the menu: a reload would end the mock session.
        await page.getByRole('menuitem', { name: 'Users' }).click()
        await page.waitForURL('/users')
        await expect(
          page.locator('[data-test="data-table"], [data-test="data-cards"]'),
        ).toBeVisible()
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `users-${suffix}`)

        await page.locator('[data-test="add-user"]').click()
        await expect(page.locator('[data-test="user-email"]')).toBeVisible()
        // Shot once the drawer has slid in: while it moves it is partly outside the window.
        await expect(page.locator('.n-drawer')).not.toHaveClass(/transition-enter/)
        await capture(page, `user-add-${suffix}`)
        await page.locator('[data-test="role-driver"]').click()
        await page.locator('[data-test="role-org_user"]').click()
        await page.locator('[data-test="roles-lift-limit"]').scrollIntoViewIfNeeded()
        await capture(page, `user-add-two-roles-${suffix}`)
        await page.locator('[data-test="cancel"]').click()
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await page.locator('[data-test^="disable-user-"]').first().click()
        await expect(page.locator('[data-test="action-text"]')).toBeVisible()
        await capture(page, `user-disable-${suffix}`)
      })

      test('drivers', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await answerUsers(page)
        await answerDriversAndVehicles(page)
        await page.goto('/login')
        await page.locator('[data-test="demo-sign-in"]').first().click()
        await page.waitForURL('/')
        if (viewport.width < 1024) {
          await page.locator('[data-test="open-menu"]').click()
        }
        // Through the menu and the pages' links: a reload would end the mock session.
        await page.getByRole('menuitem', { name: 'Drivers' }).click()
        await page.waitForURL('/drivers')
        await expect(page.locator('[data-test="driver-link"]')).toHaveCount(3)
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `drivers-${suffix}`)

        await page.locator('[data-test="driver-link"]', { hasText: 'Oscar User' }).click()
        await expect(page.locator('[data-test="assignment"]')).toHaveCount(1)
        await capture(page, `driver-${suffix}`)

        await page.locator('[data-test="edit-licence"]').click()
        await expect(page.locator('[data-test="licence-date"]')).toBeVisible()
        await capture(page, `driver-licence-${suffix}`)
        await page.locator('[data-test="cancel"]').click()
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await page.locator('[data-test="edit-driver"]').click()
        await expect(page.locator('[data-test="driver-user"]')).toBeVisible()
        await capture(page, `driver-edit-${suffix}`)
        await page.locator('[data-test="cancel"]').click()
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await page.locator('[data-test="assignment"] a').click()
        await expect(page.locator('[data-test="assignment"]')).toHaveCount(2)
        await capture(page, `vehicle-drivers-${suffix}`)

        await page.locator('[data-test="assign-driver"]').click()
        await expect(page.locator('[data-test="start-date"]')).toBeVisible()
        await capture(page, `assign-driver-${suffix}`)
        await page.locator('[data-test="cancel"]').click()
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await page.locator('[data-test="end-assignment"]').click()
        await expect(page.locator('[data-test="end-text"]')).toBeVisible()
        await capture(page, `end-assignment-${suffix}`)
        await page.locator('[data-test="end-cancel"]').click()
        await expect(page.locator('[data-test="end-text"]')).toHaveCount(0)

        await page.locator('[data-test="return-vehicle"]').click()
        await expect(page.locator('[data-test="return-text"]')).toBeVisible()
        await capture(page, `return-vehicle-${suffix}`)
        await page.locator('[data-test="return-cancel"]').click()
        await expect(page.locator('[data-test="return-text"]')).toHaveCount(0)

        await page.locator('[data-test="add-record"]').click()
        await page.locator('[data-test="obligation"]').click()
        await page.locator('.n-base-select-option', { hasText: 'CoF' }).click()
        await page.locator('[data-test="result"]').click()
        await page.locator('.n-base-select-option', { hasText: 'Failed' }).click()
        await expect(page.locator('[data-test="failure-reason-input"]')).toBeVisible()
        await capture(page, `failed-inspection-${suffix}`)
      })

      test('vehicle log', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await answerDriversAndVehicles(page)
        await page.goto('/login')
        await page.locator('[data-test="demo-sign-in"]').first().click()
        await page.waitForURL('/')
        const openPage = async (name: string) => {
          if (viewport.width < 1024) await page.locator('[data-test="open-menu"]').click()
          await page.getByRole('menuitem', { name, exact: true }).click()
        }
        await openPage('Costs')
        await page.waitForURL('/costs')
        await expect(page.locator('[data-test="entry-name"]')).toHaveCount(3)
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `costs-${suffix}`)

        await openPage('Maintenance')
        await page.waitForURL('/maintenance')
        await expect(page.locator('[data-test="entry-name"]')).toHaveCount(1)
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `maintenance-${suffix}`)

        await page.getByRole('link', { name: 'KFT1019' }).first().click()
        await expect(page.locator('[data-test="entry"]')).toHaveCount(3)
        await page.locator('[data-test="vehicle-log"]').scrollIntoViewIfNeeded()
        await capture(page, `vehicle-log-${suffix}`)

        // A record with no cost offers to add it.
        await page.locator('[data-test="add-cost"]').scrollIntoViewIfNeeded()
        await capture(page, `record-add-cost-${suffix}`)
        await page.locator('[data-test="add-cost"]').click()
        await expect(page.locator('[data-test="record-amount-input"]')).toBeVisible()
        await capture(page, `add-cost-${suffix}`)
        await page.locator('[data-test="cancel"]').click()
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await page.locator('[data-test="add-entry"]').click()
        for (const type of ['Fuel', 'Service']) {
          await page.locator('[data-test="entry-type"]').click()
          await page.locator('.n-base-select-option', { hasText: type }).click()
          await expect(page.locator('.n-base-select-menu')).toBeHidden()
          await capture(page, `add-entry-${type.toLowerCase()}-${suffix}`)
        }
        await page.locator('[data-test="cancel"]').click()
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await turnFilesOn(page)
        await page.locator('[data-test="vehicle-log"]').scrollIntoViewIfNeeded()
        await expect(page.locator('[data-test="no-receipt"]')).toHaveCount(2)
        await capture(page, `vehicle-log-files-${suffix}`)
        for (const [name, list] of [
          ['entry', 'vehicle-log'],
          ['record', 'records'],
        ]) {
          await page.locator(`[data-test="${list}"] [data-test="open-files"]`).first().click()
          await expect(page.locator('[data-test="add-file"]')).toBeVisible()
          if (name === 'entry')
            await expect(page.locator('[data-test="file-link"] img')).toBeVisible()
          await expect(page.locator('.n-drawer')).not.toHaveClass(/transition-enter/)
          await capture(page, `photos-${name}-${suffix}`)
          await page.keyboard.press('Escape')
          await expect(page.locator('.n-drawer')).toHaveCount(0)
        }
      })

      test('vehicle photos', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await answerDriversAndVehicles(page)
        await page.goto('/login')
        await page.locator('[data-test="demo-sign-in"]').first().click()
        await page.waitForURL('/')
        await turnFilesOn(page)
        await answerVehiclePhotos(page)
        if (viewport.width < 1024) await page.locator('[data-test="open-menu"]').click()
        await page.getByRole('menuitem', { name: 'Vehicles', exact: true }).click()
        await page.waitForURL('/vehicles')
        await expect(page.locator('[data-test="photo-thumb"] img')).toHaveCount(2)
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `vehicles-photos-${suffix}`)

        await page.locator('[data-test="photo-thumb"]').first().click()
        await expect(page.locator('[data-test="photo-large"]')).toBeVisible()
        // With the keyboard alone (criterion 8), the focus kept inside.
        await page.keyboard.press('ArrowRight')
        await expect(page.locator('[data-test="photo-number"]')).toHaveText('2 of 4')
        await expect(page.locator('[data-test="photo-large"]')).toBeVisible()
        await expect(page.locator('[data-test="photo-viewer"]')).not.toHaveClass(/transition/)
        await capture(page, `photo-viewer-${suffix}`)
        await page.keyboard.press('Escape')
        await expect(page.locator('[data-test="photo-viewer"]')).toHaveCount(0)

        // Real pictures through the browser's own drawing: made smaller, with the sizes shown.
        await page.locator('[data-test="add-vehicle"]').click()
        const png = await page.evaluate(() => {
          const canvas = document.createElement('canvas')
          canvas.width = 2400
          canvas.height = 1600
          const context = canvas.getContext('2d')!
          const noise = context.createImageData(2400, 1600)
          for (let i = 0; i < noise.data.length; i++)
            noise.data[i] = i % 4 === 3 ? 255 : 150 + Math.random() * 24
          context.putImageData(noise, 0, 0)
          context.fillStyle = '#0F766E'
          context.fillRect(200, 300, 2000, 1000)
          return canvas.toDataURL('image/png').split(',')[1]!
        })
        await page.locator('[data-test="picker-input"]').setInputFiles({
          name: 'truck-front.png',
          mimeType: 'image/png',
          buffer: Buffer.from(png, 'base64'),
        })
        await expect(page.locator('[data-test="chosen-photo"]')).toContainText('sent as')
        await page.locator('[data-test="photo-picker"]').scrollIntoViewIfNeeded()
        await expect(page.locator('.n-drawer')).not.toHaveClass(/transition-enter/)
        await capture(page, `add-vehicle-photos-${suffix}`)
        await page.locator('[data-test="cancel"]').click()
        await expect(page.locator('.n-drawer')).toHaveCount(0)

        await page.locator('[data-test="vehicle-link"]').first().click()
        await expect(page.locator('[data-test="photo-gallery"] img')).toHaveCount(4)
        await capture(page, `vehicle-photos-${suffix}`)
      })

      test('roles', async ({ page }) => {
        await answerDashboardAndTodos(page)
        await answerRoles(page)
        await page.goto('/login')
        await page.locator('[data-test="demo-sign-in"]').first().click()
        await page.waitForURL('/')
        if (viewport.width < 1024) {
          await page.locator('[data-test="open-menu"]').click()
        }
        await page.getByRole('menuitem', { name: 'Roles' }).click()
        await page.waitForURL('/roles')
        await expect(page.locator('[data-test="role-row"]')).toHaveCount(4)
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `roles-${suffix}`)

        await page.getByRole('link', { name: 'Organisation Admin' }).click()
        await expect(page.locator('[data-test="permission-tree"]')).toBeVisible()
        await capture(page, `role-admin-${suffix}`)
        await page.locator('[data-test="back-to-list"]').click()
        await page.getByRole('link', { name: 'Organisation User' }).click()
        await expect(page.locator('[data-test="permission-tree"]')).toBeVisible()
        await capture(page, `role-edit-${suffix}`)
        await page.locator('[data-test="back-to-list"]').click()
        await page.getByRole('link', { name: 'Driver', exact: true }).click()
        await expect(page.locator('[data-test="permission-tree"]')).toBeVisible()
        await capture(page, `role-driver-${suffix}`)

        await page.locator('[data-test="role-name"] input').fill('Couriers')
        await page.locator('[data-test="back-to-list"]').click()
        await expect(page.locator('[data-test="unsaved-dialog"]')).toBeVisible()
        // As wide as a dialog, not as the window; it grows to that while it opens.
        const width = async () =>
          (await page.locator('[data-test="unsaved-dialog"]').boundingBox())?.width
        await expect.poll(width).toBe(Math.min(480, viewport.width - 32))
        await capture(page, `role-unsaved-${suffix}`)
        await page.locator('[data-test="unsaved-leave"]').click()
        await page.waitForURL('/roles')
      })

      test('role templates', async ({ page }) => {
        await answerRoles(page)
        await signInAsSuperAdmin(page)
        if (viewport.width < 1024) {
          await page.locator('[data-test="open-menu"]').click()
        }
        await page.getByRole('menuitem', { name: 'Roles' }).click()
        await page.waitForURL('/roles')
        await expect(page.locator('[data-test="role-row"]')).toHaveCount(4)
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `role-templates-${suffix}`)
      })

      test('organisations list', async ({ page }) => {
        await answerOrganisations(page)
        await signInAsSuperAdmin(page)
        if (viewport.width < 1024) {
          await page.locator('[data-test="open-menu"]').click()
        }
        await page.getByRole('menuitem', { name: 'Organisations' }).click()
        await page.waitForURL('/tenants')
        await expect(
          page.locator('[data-test="data-table"], [data-test="data-cards"]'),
        ).toBeVisible()
        await expect(page.locator('.n-drawer')).toHaveCount(0)
        await capture(page, `organisations-${suffix}`)

        if (viewport.width >= 768) {
          // The keyboard reaches a column's sort and uses it (NFR-4): Tab to it, then Enter and Space.
          const sort = page.locator('[data-test="sort-tradingName"]')
          await page.locator('[data-test="organisation-search"] input').focus()
          for (
            let i = 0;
            i < 10 && !(await sort.evaluate((b) => b === document.activeElement));
            i++
          ) {
            await page.keyboard.press('Tab')
          }
          await expect(sort).toBeFocused()
          await expect(sort).toHaveCSS('outline-style', 'solid')
          await page.keyboard.press('Enter')
          await page.waitForURL('/tenants?sort=tradingName')
          await expect(page.locator('tbody tr').first()).toContainText('Bay of Plenty Buses')
          await page.keyboard.press(' ')
          await page.waitForURL('/tenants?sort=-tradingName')
          await expect(page.locator('tbody tr').first()).toContainText('Wellington Electrical')
        }
      })
    })
  }
}

// main.ts loads the bundled fonts and theme.css; Vitest mounts App.vue without main.ts, so this checks them.
test('bundled fonts and the shared type rules load', async ({ page }) => {
  await page.goto('/login')
  await expect(page.locator('[data-test="demo-sign-in"]')).toHaveCount(4)
  const result = await page.evaluate(async () => {
    await document.fonts.load('14px "Inter Variable"')
    await document.fonts.load('14px "JetBrains Mono"')
    const loaded = (family: string) =>
      [...document.fonts].some(
        (f) => f.family.replace(/"/g, '') === family && f.status === 'loaded',
      )
    const probe = (tag: string, className = '') => {
      const el = document.createElement(tag)
      el.className = className
      el.textContent = '0123'
      document.body.append(el)
      const style = getComputedStyle(el)
      const out = {
        size: style.fontSize,
        weight: style.fontWeight,
        numeric: style.fontVariantNumeric,
      }
      el.remove()
      return out
    }
    return {
      // fonts.check() is also true when no such face exists, so look for a loaded face by family.
      inter: loaded('Inter Variable'),
      mono: loaded('JetBrains Mono'),
      bodyFont: getComputedStyle(document.body).fontFamily,
      num: probe('span', 'num'),
      caption: probe('span', 'caption'),
      h1: probe('h1'),
    }
  })
  expect(result.inter).toBe(true)
  expect(result.mono).toBe(true)
  expect(result.bodyFont).toMatch(/^"Inter Variable"/)
  expect(result.num.numeric).toBe('tabular-nums')
  expect(result.caption).toMatchObject({ size: '12px', weight: '400' })
  expect(result.h1).toMatchObject({ size: '20px', weight: '600' })
})
