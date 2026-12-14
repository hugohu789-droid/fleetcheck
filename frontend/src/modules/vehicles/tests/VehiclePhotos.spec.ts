import { flushPromises } from '@vue/test-utils'
import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { NInputNumber, NSelect } from 'naive-ui'
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { MockInstance } from 'vitest'

import { handlers } from '@/mocks/handlers'
import type { StoredFile } from '@/modules/files'
import { uninstallAuth } from '@/shared/api/http'
import { emptyLog } from '@/shared/testing/emptyLog'
import { fakePicture } from '@/shared/testing/fakeCanvas'
import { resetMedia } from '@/shared/testing/matchMedia'
import { openAppAs } from '@/shared/testing/openApp'

import { summary, vehicle, vehicleId } from './vehicleTestApp'

// Vehicle photos on the pages (specs/vehicles.md, "Vehicle photos", criteria 1, 2, 4, 5, 7 and 8), against answers
// shaped as the real API's.

const newId = '01937000-0000-7000-8000-000000000009'
const photo = (n: number): StoredFile => ({
  id: `01937000-0000-7000-8000-00000000090${n}`,
  fileName: `truck-${n}.jpg`,
  contentType: 'image/jpeg',
  size: 1000,
})

let current = vehicle()
let sent: string[] = []
let opened: string[] = []
let refused: number[] = [] // The uploads, counted from 1, that the API refuses.
let waiting: Promise<void> | undefined // What an upload waits for before it is answered.
let formFields: MockInstance<FormData['append']>

const server = setupServer(
  emptyLog,
  http.get('/api/vehicles', () =>
    HttpResponse.json({
      items: [
        summary({ mainPhotoId: photo(1).id }),
        summary({ id: newId, plate: 'KFT102', mainPhotoId: null }),
      ],
      total: 2,
      page: 1,
      pageSize: 20,
    }),
  ),
  http.post('/api/vehicles', () => {
    sent.push('vehicle')
    current = vehicle({ id: newId, plate: 'NEW1' })
    return HttpResponse.json(current, { status: 201 })
  }),
  http.get('/api/vehicles/:id', () => HttpResponse.json(current)),
  http.get('/api/vehicles/:id/assignments', () => HttpResponse.json([])),
  http.get('/api/files/:id', ({ request }) => {
    const url = new URL(request.url)
    opened.push(url.pathname.split('/').pop()! + url.search)
    return HttpResponse.arrayBuffer(new Uint8Array([0xff, 0xd8, 0xff]).buffer, {
      headers: { 'Content-Type': 'image/jpeg' },
    })
  }),
  http.post('/api/vehicles/:id/files', async ({ request }) => {
    sent.push(new URL(request.url).pathname)
    const n = sent.filter((path) => path.endsWith('/files')).length
    await waiting
    if (refused.includes(n)) return HttpResponse.json({ status: 500 }, { status: 500 })
    current = { ...current, photos: [...current.photos, photo(n)] }
    return HttpResponse.json(photo(n), { status: 201 })
  }),
  http.post('/api/files/:id/remove', ({ request }) => {
    sent.push(new URL(request.url).pathname)
    return new HttpResponse(null, { status: 204 })
  }),
  ...handlers,
)
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
beforeEach(() => {
  current = vehicle()
  sent = []
  opened = []
  refused = []
  waiting = undefined
  fakePicture(4000, 3000)
  formFields = vi.spyOn(FormData.prototype, 'append')
  // jsdom has neither.
  let made = 0
  URL.createObjectURL = vi.fn(() => `blob:picture-${++made}`)
  URL.revokeObjectURL = vi.fn()
})
afterEach(() => {
  app?.unmount()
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
// A closed dialog stays in jsdom, hidden: its leaving animation never ends there.
const viewerOpen = () => !!find('photo-viewer') && find('photo-viewer')!.style.display !== 'none'
const press = async (key: string) => {
  ;(document.activeElement ?? document.body).dispatchEvent(
    new KeyboardEvent('keydown', { key, code: key, bubbles: true }),
  )
  await flushPromises()
}
async function choose(name: string, files: File[]) {
  await vi.waitFor(() => expect(find(name)).not.toBeNull())
  const input = find(name) as HTMLInputElement
  Object.defineProperty(input, 'files', { configurable: true, value: files })
  input.dispatchEvent(new Event('change'))
  await flushPromises()
}
const picture = (name: string, size = 1, type = 'image/jpeg') =>
  new File([new Uint8Array(size)], name, { type })
// Taken down after each test, so its pictures still on their way are not counted in the next one.
let app: Awaited<ReturnType<typeof openAppAs>>['wrapper'] | undefined
async function open(
  path: string,
  loaded: string,
  filesEnabled = true,
  role = 'Organisation Admin',
) {
  const me = { filesEnabled, maxFileSizeMb: 1 }
  const answer = await openAppAs(role, path, `[data-test="${loaded}"]`, undefined, me)
  app = answer.wrapper
  return answer
}
const openVehicle = (filesEnabled = true, role?: string) =>
  open(`/vehicles/${vehicleId}`, 'vehicle-detail', filesEnabled, role)

describe('the vehicles list', () => {
  it('asks for one small picture of each vehicle with a photo, and shows a truck for the others', async () => {
    await open('/vehicles', 'vehicle-link')
    await vi.waitFor(() => expect(find('photo-thumb')?.querySelector('img')).toBeTruthy())
    expect(all('photo-thumb')).toHaveLength(1)
    expect(all('no-photo')).toHaveLength(1)
    expect(opened).toEqual([`${photo(1).id}?size=small`])
  })

  it("opens all of a vehicle's photos large, and the keyboard moves and closes", async () => {
    current = vehicle({ photos: [photo(1), photo(2), photo(3)] })
    await open('/vehicles', 'vehicle-link')
    await click('photo-thumb')
    await shown('photo-number', '1 of 3')
    expect(find('photo-viewer')!.textContent).toContain('KFT101')
    await vi.waitFor(() => expect(opened).toContain(photo(1).id))

    await press('ArrowRight')
    await shown('photo-number', '2 of 3')
    await press('ArrowLeft')
    await press('ArrowLeft')
    await shown('photo-number', '3 of 3')
    await click('photo-next')
    await shown('photo-number', '1 of 3')

    await press('Escape')
    await vi.waitFor(() => expect(viewerOpen()).toBe(false))
    await press('ArrowRight')
    expect(viewerOpen()).toBe(false)
  })
})

describe('the vehicle page', () => {
  it('shows the main photo, the others small, and opens the one clicked', async () => {
    current = vehicle({ photos: [photo(1), photo(2)] })
    await openVehicle()
    await vi.waitFor(() => expect(opened).toEqual([photo(1).id, `${photo(2).id}?size=small`]))
    await click('photo-thumb', 1)
    await shown('photo-number', '2 of 2')
    await click('photo-close')
    await vi.waitFor(() => expect(viewerOpen()).toBe(false))
  })

  it('adds a photo with its small picture and says what it was made to', async () => {
    await openVehicle()
    expect(find('change-photos')!.textContent).toContain('Add photo')
    await click('change-photos')
    await shown('files-hint', 'made smaller automatically, to under 1 MB')
    await choose('file-input', [picture('IMG_7.png', 3 * 1024 * 1024, 'image/png')])

    await shown('files-sent', 'Photo added: 3.0 MB, sent as 1 KB.')
    expect(sent).toEqual([`/api/vehicles/${vehicleId}/files`])
    expect(formFields.mock.calls.map(([field, , name]) => [field, name])).toEqual([
      ['file', 'IMG_7.jpg'],
      ['thumbnail', 'IMG_7.jpg'],
    ])
    await vi.waitFor(() => expect(all('photo-thumb')).toHaveLength(1))
  })

  it('is only looked at by who may not edit vehicles', async () => {
    current = vehicle({ photos: [photo(1)] })
    await openVehicle(true, 'Organisation User')
    await vi.waitFor(() => expect(all('photo-thumb')).toHaveLength(1))
    expect(find('change-photos')).toBeNull()
  })

  it('has no photo column when there is none and nobody to add one', async () => {
    await openVehicle(true, 'Organisation User')
    expect(find('photo-gallery')).toBeNull()
  })

  it("lets an archived vehicle's photos be removed, not added", async () => {
    current = vehicle({ operationalStatus: 'archived', photos: [photo(1)] })
    await openVehicle()
    await click('change-photos')
    await shown('files-no-new', 'gets no new ones')
    expect(find('add-file')).toBeNull()
    expect(find('remove-file')).not.toBeNull()
  })
})

describe('adding a vehicle with photos', () => {
  async function openForm(filesEnabled = true) {
    const { wrapper } = await open('/vehicles', 'vehicle-link', filesEnabled)
    await click('add-vehicle')
    await vi.waitFor(() => expect(find('plate')).not.toBeNull())
    const type = (name: string, value: string) => {
      const input = find(name)!.querySelector('input')!
      input.value = value
      input.dispatchEvent(new Event('input'))
    }
    type('plate', 'NEW1')
    type('make', 'Isuzu')
    type('model', 'FVR')
    for (const [name, value] of [
      ['year', 2020],
      ['gvm', 15000],
    ] as const)
      wrapper
        .findAllComponents(NInputNumber)
        .find((c) => c.attributes('data-test') === name)!
        .vm.$emit('update:value', value)
    for (const [name, value] of [
      ['jurisdiction', 'NZ'],
      ['use', 'commercial'],
      ['fuel', 'diesel'],
    ] as const)
      wrapper
        .findAllComponents(NSelect)
        .find((c) => c.attributes('data-test') === name)!
        .vm.$emit('update:value', value)
    await flushPromises()
  }

  it('shows each photo with its size before and after, and leaves out what is not a picture or one too many', async () => {
    await openForm()
    await shown('picker-hint', 'Photos over 1 MB are made smaller automatically')
    await choose('picker-input', [
      picture('a.jpg', 5.2 * 1024 * 1024),
      picture('b.pdf', 1, 'text/pdf'),
    ])
    await shown('chosen-photo', '5.2 MB, sent as 1 KB')
    await shown('picker-error', 'b.pdf: Choose a JPEG or PNG picture.')

    await choose(
      'picker-input',
      ['c', 'd', 'e', 'f', 'g'].map((name) => picture(`${name}.jpg`)),
    )
    await vi.waitFor(() => expect(all('chosen-photo')).toHaveLength(5))
    await shown('picker-error', 'At most 5 photos')
    expect(find('choose-photo')).toBeNull()

    await click('leave-out')
    await vi.waitFor(() => expect(all('chosen-photo')).toHaveLength(4))
    expect(sent).toEqual([])
  })

  it("sends them after the vehicle, and names the one that failed on the vehicle's page", async () => {
    refused = [2]
    await openForm()
    await choose(
      'picker-input',
      ['a', 'b', 'c'].map((name) => picture(`${name}.jpg`)),
    )
    await vi.waitFor(() => expect(all('chosen-photo')).toHaveLength(3))
    await click('submit')

    const files = `/api/vehicles/${newId}/files`
    await vi.waitFor(() => expect(sent).toEqual(['vehicle', files, files, files]))
    await vi.waitFor(() => expect(find('vehicle-detail')).not.toBeNull())
    await vi.waitFor(() => expect(all('photo-thumb')).toHaveLength(2))
    await vi.waitFor(() => expect(opened).toHaveLength(3)) // The list's and these two.
    expect(document.body.textContent).toContain(
      'The vehicle was added, but not these photos: photo 2 (b.jpg). You can add them here.',
    )
  })

  it('stays open while the photos are on their way, so a failed one is still named', async () => {
    refused = [1]
    let answer = () => {}
    waiting = new Promise((resolve) => (answer = resolve))
    await openForm()
    await choose('picker-input', [picture('a.jpg')])
    await vi.waitFor(() => expect(all('chosen-photo')).toHaveLength(1))
    const close = () => document.body.querySelector<HTMLElement>('.n-drawer-header__close')
    expect(close()).not.toBeNull()
    await click('submit')
    await vi.waitFor(() => expect(sent).toHaveLength(2))

    expect(close()).toBeNull()
    await press('Escape')
    document.body.querySelector<HTMLElement>('.n-drawer-mask')!.click()
    await flushPromises()
    expect(document.body.querySelector<HTMLElement>('.n-drawer')!.style.display).not.toBe('none')
    expect(find('vehicle-detail')).toBeNull()

    answer()
    await vi.waitFor(() => expect(find('vehicle-detail')).not.toBeNull())
    expect(document.body.textContent).toContain('not these photos: photo 1 (a.jpg).')
  })

  it('works as before where files are off, with nothing of photos on any page', async () => {
    await openForm(false)
    expect(find('photo-picker')).toBeNull()
    expect(find('no-photo')).toBeNull()
    await click('submit')
    await vi.waitFor(() => expect(find('vehicle-detail')).not.toBeNull())
    expect(sent).toEqual(['vehicle'])
    expect(find('photo-gallery')).toBeNull()
    expect(opened).toEqual([])
  })
})
