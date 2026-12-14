import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import {
  afterAll,
  afterEach,
  beforeAll,
  beforeEach,
  describe,
  expect,
  it,
  vi,
  type MockInstance,
} from 'vitest'

import { handlers } from '@/mocks/handlers'
import { uninstallAuth } from '@/shared/api/http'
import { fakePicture } from '@/shared/testing/fakeCanvas'
import { resetMedia } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'

import type { StoredFile } from '../types'

// Receipts and photos on the pages (specs/maintenance-and-usage.md, "Vehicle log", task 3), against answers shaped as
// the real API's.

const id = (n: number) => `01937000-0000-7000-8000-${String(n).padStart(12, '0')}`
const file = (n: number): StoredFile => ({
  id: id(900 + n),
  fileName: `receipt-${n}.jpg`,
  contentType: 'image/jpeg',
  size: 1000,
})
const entry = (n: number, overrides: object = {}) => ({
  id: id(n),
  vehicle: { id: id(501), plate: 'KFT101' },
  type: 'tolls',
  date: '2026-12-10',
  amount: 5,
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
  addedBy: null,
  canChange: true,
  files: [] as StoredFile[],
  rowVersion: 1,
  ...overrides,
})
const record = (files: StoredFile[]) => ({
  id: id(701),
  obligationCode: 'wof',
  issuedOn: '2026-12-02',
  expiryDate: '2027-12-02',
  endOdometerKm: null,
  certificateNumber: null,
  notes: null,
  result: 'passed',
  failureReason: null,
  placeName: null,
  placeAddress: null,
  odometerKm: null,
  addedBy: null,
  amount: null,
  currency: null,
  canAddCost: false,
  files,
})
const vehicle = () => ({
  id: id(501),
  plate: 'KFT101',
  make: 'Isuzu',
  model: 'FVR',
  year: 2019,
  jurisdictionCode: 'NZ',
  operationalStatus: 'in_service',
  complianceStatus: 'ok',
  reviewStatus: 'none',
  notRoadLegal: false,
  nextDue: null,
  nextDueDistance: null,
  assignedDrivers: [],
  assignedToMe: false,
  vin: null,
  use: 'commercial',
  gvmKg: 15000,
  fuelType: 'diesel',
  firstRegisteredNz: null,
  firstRegisteredAnywhere: null,
  odometer: null,
  dueItems: [],
  records: [record(recordFiles)],
  odometerReadings: [],
  myAssignmentId: null,
  nextServiceDate: null,
  nextServiceKm: null,
  photos: [],
  rowVersion: 7,
})

let entries: ReturnType<typeof entry>[] = []
let recordFiles: StoredFile[] = []
let sent: string[] = []
let listReads = 0
// What the page puts in the form: the body itself cannot be read back in jsdom.
let formFields: MockInstance<FormData['append']>
let refusal: (() => Response) | undefined

const server = setupServer(
  http.get('/api/log-entries', () => {
    listReads++
    return HttpResponse.json({
      items: entries,
      total: entries.length,
      page: 1,
      pageSize: 20,
      totalAmount: 5,
      currency: 'NZD',
    })
  }),
  http.get('/api/vehicles/:id', () => HttpResponse.json(vehicle())),
  http.get('/api/vehicles/:id/assignments', () => HttpResponse.json([])),
  http.get('/api/files/:id', ({ params }) =>
    params.id === id(909)
      ? new HttpResponse(null, { status: 404 })
      : HttpResponse.arrayBuffer(new Uint8Array([0xff, 0xd8, 0xff]).buffer, {
          headers: { 'Content-Type': 'image/jpeg' },
        }),
  ),
  http.post('/api/:owners/:id/files', ({ request }) => {
    sent.push(new URL(request.url).pathname)
    return refusal?.() ?? HttpResponse.json(file(5), { status: 201 })
  }),
  http.post('/api/files/:id/remove', ({ request }) => {
    sent.push(new URL(request.url).pathname)
    return refusal?.() ?? new HttpResponse(null, { status: 204 })
  }),
  ...handlers,
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => {
  entries = [entry(1)]
  recordFiles = []
  sent = []
  listReads = 0
  refusal = undefined
  fakePicture(4000, 3000)
  formFields = vi.spyOn(FormData.prototype, 'append')
  // jsdom has neither.
  URL.createObjectURL = vi.fn(() => 'blob:picture')
  URL.revokeObjectURL = vi.fn()
})
afterEach(() => {
  server.resetHandlers()
  uninstallAuth()
  resetMedia()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})
afterAll(() => server.close())

const all = (name: string) =>
  Array.from(document.body.querySelectorAll<HTMLElement>(`[data-test="${name}"]`))
const find = (name: string) => all(name)[0] ?? null
async function click(name: string, index = 0) {
  await vi.waitFor(() => expect(all(name).length).toBeGreaterThan(index))
  all(name)[index]!.click()
  await flushPromises()
}
const shown = (name: string, text: string) =>
  vi.waitFor(() => expect(find(name)?.textContent).toContain(text))
async function choosePhoto(type = 'image/jpeg') {
  await vi.waitFor(() => expect(find('file-input')).not.toBeNull())
  const input = find('file-input') as HTMLInputElement
  Object.defineProperty(input, 'files', {
    configurable: true,
    value: [new File(['x'], 'IMG_1.jpg', { type })],
  })
  // Setting an empty value is all a page may do; with `files` replaced jsdom has nothing to clear.
  input.dispatchEvent(new Event('change'))
  await flushPromises()
}
const open = (path: string, loaded: string, filesEnabled = true) =>
  openAppAs('Organisation Admin', path, `[data-test="${loaded}"]`, undefined, {
    filesEnabled,
    maxFileSizeMb: 2,
  })
const openVehicle = (filesEnabled = true) =>
  open(`/vehicles/${id(501)}`, 'vehicle-detail', filesEnabled)
const log = () => find('vehicle-log')!

describe('the photos of a log entry', () => {
  it('are added, shown, counted and removed', async () => {
    await openVehicle()
    await shown('no-receipt', 'No receipt')
    log().querySelector<HTMLElement>('[data-test="open-files"]')!.click()
    await shown('files-hint', 'at most 5 photos of 2 MB each')
    expect(find('files-price-note')).toBeNull()
    expect(document.body.textContent).toContain('Photos: Tolls, 10 Dec 2026')
    expect(find('file-input')!.getAttribute('accept')).toBe('image/jpeg,image/png')

    await choosePhoto()
    await vi.waitFor(() => expect(sent).toEqual([`/api/log-entries/${id(1)}/files`]))
    // The photo drawn again (1,000 bytes here), not the one chosen (1 byte), which still has its place and time.
    expect(formFields.mock.calls).toEqual([['file', expect.any(Blob), 'IMG_1.jpg']])
    const photo = formFields.mock.calls[0]![1] as Blob
    expect([photo.type, photo.size]).toEqual(['image/jpeg', 1000])
    await vi.waitFor(() =>
      expect(find('file-link')?.querySelector('img')?.alt).toBe('receipt-5.jpg'),
    )
    await vi.waitFor(() => expect(log().textContent).toContain('Photos (1)'))
    expect(find('no-receipt')).toBeNull()

    await click('remove-file')
    await vi.waitFor(() =>
      expect(
        document.body.querySelector('.n-popconfirm__action .n-button--error-type'),
      ).toBeTruthy(),
    )
    document.body.querySelector<HTMLElement>('.n-popconfirm__action .n-button--error-type')!.click()
    await vi.waitFor(() => expect(sent).toContain(`/api/files/${id(905)}/remove`))
    await shown('no-files', 'No photos yet.')
    await shown('no-receipt', 'No receipt')
    expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:picture')
  })

  it('are refused in the page when not a picture or too large, and by the API with its reason', async () => {
    await openVehicle()
    await vi.waitFor(() => expect(find('entry')).not.toBeNull())
    log().querySelector<HTMLElement>('[data-test="open-files"]')!.click()
    await choosePhoto('application/pdf')
    await shown('files-error', 'Choose a JPEG or PNG picture.')

    fakePicture(4000, 3000, () => 2 * 1024 * 1024 + 1)
    await choosePhoto()
    await shown('files-error', 'This photo is over 2 MB')
    expect(sent).toEqual([])

    // The limit was lowered since the user signed in.
    fakePicture(4000, 3000)
    refusal = () =>
      HttpResponse.json(
        { status: 400, title: 'Invalid', errors: { file: ['A file is at most 1 MB.'] } },
        { status: 400 },
      )
    await choosePhoto()
    await shown('files-error', 'A file is at most 1 MB.')
    expect(listReads).toBe(1)

    // Past the 7 days by now: the list is read again.
    refusal = () => HttpResponse.json({ status: 403, title: 'Forbidden' }, { status: 403 })
    await choosePhoto()
    await shown('files-error', 'You can no longer change these photos.')
    await vi.waitFor(() => expect(listReads).toBe(2))
  })

  it('stop at five', async () => {
    entries = [entry(1, { files: [1, 2, 3, 4, 5].map(file) })]
    await openVehicle()
    await vi.waitFor(() => expect(log().textContent).toContain('Photos (5)'))
    log().querySelector<HTMLElement>('[data-test="open-files"]')!.click()
    await shown('files-full', 'At most 5 photos.')
    expect(find('add-file')).toBeNull()
  })

  it('are only looked at by who may not change the entry, also on the Costs page', async () => {
    entries = [
      entry(1, { canChange: false, files: [file(1), file(9)] }),
      entry(2, { canChange: false }),
    ]
    await open('/costs', 'entry-name')
    expect(all('open-files')).toHaveLength(1)
    await click('open-files')
    await vi.waitFor(() => expect(find('file-link')).not.toBeNull())
    await shown('file-failed', 'This photo could not be opened.')
    expect(find('remove-file')).toBeNull()
    expect(find('add-file')).toBeNull()
  })
})

describe('the photos of a compliance record', () => {
  it('are added with a note about prices, and counted on the record', async () => {
    entries = []
    await openVehicle()
    await click('open-files')
    expect(document.body.textContent).toContain('Photos: WoF record, 2 Dec 2026')
    await shown('files-price-note', 'Everyone who sees this vehicle can open these photos.')

    await choosePhoto()
    await vi.waitFor(() => expect(sent).toEqual([`/api/compliance-records/${id(701)}/files`]))
    await vi.waitFor(() => expect(find('record')?.textContent).toContain('Photos (1)'))
  })
})

it('shows no photo button and no "No receipt" where files are off, only that the local version has them', async () => {
  entries = [entry(1, { files: [file(1)] }), entry(2)]
  await openVehicle(false)
  await shown('files-off', 'Receipts can be added in the local version')
  await vi.waitFor(() => expect(all('entry')).toHaveLength(2))
  expect(find('open-files')).toBeNull()
  expect(find('no-receipt')).toBeNull()
  expect(find('add-entry')).not.toBeNull()
})
