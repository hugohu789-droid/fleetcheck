import { afterEach, describe, expect, it, vi } from 'vitest'

import { fakePicture } from '@/shared/testing/fakeCanvas'

import { formatSize, jpegName, makeThumbnail, shrinkPhoto } from '../photo'

// specs/maintenance-and-usage.md, "Vehicle log", task 3: photos are made smaller before they are sent.
afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

const file = (type = 'image/jpeg') => new File(['x'], 'IMG_1.jpg', { type })
const mb = 1024 * 1024

describe('shrinkPhoto', () => {
  it.each([
    [4032, 3024, 2000, 1500],
    [3024, 4032, 1500, 2000],
    [800, 600, 800, 600], // Never enlarged.
    [9000, 2, 2000, 1],
  ])('draws %i × %i as %i × %i', async (width, height, toWidth, toHeight) => {
    const { drawn } = fakePicture(width, height)
    const photo = await shrinkPhoto(file('image/png'), mb)

    expect(drawn).toEqual([{ width: toWidth, height: toHeight }])
    expect(photo.type).toBe('image/jpeg')
  })

  it('lowers the quality until the photo fits', async () => {
    const { qualities } = fakePicture(4000, 3000, (quality) => quality * 2 * mb)
    const photo = await shrinkPhoto(file(), mb)

    expect(qualities).toEqual([0.85, 0.7, 0.5])
    expect(photo.size).toBe(mb)
  })

  it('says when no quality fits', async () => {
    fakePicture(4000, 3000, () => mb + 1)
    await expect(shrinkPhoto(file(), mb)).rejects.toMatchObject({ reason: 'tooLarge' })
  })

  it('refuses what is not a JPEG or PNG, by its type or by what is inside', async () => {
    fakePicture(100, 100)
    await expect(shrinkPhoto(file('application/pdf'), mb)).rejects.toMatchObject({
      reason: 'notPicture',
    })
    vi.stubGlobal('createImageBitmap', () => Promise.reject(new DOMException('no picture')))
    await expect(shrinkPhoto(file(), mb)).rejects.toMatchObject({ reason: 'notPicture' })
  })
})

// specs/vehicles.md, "Vehicle photos": the small picture has at most 480 pixels on its long side and 200 KB.
it('draws the small picture of a photo', async () => {
  const { drawn, qualities } = fakePicture(2000, 1500, (quality) => quality * 300 * 1024)
  const small = await makeThumbnail(file())

  expect(drawn).toEqual([{ width: 480, height: 360 }])
  expect(qualities).toEqual([0.85, 0.7, 0.5])
  expect(small.size).toBeLessThanOrEqual(200 * 1024)
})

it.each([
  [1, '1 KB'],
  [640 * 1024, '640 KB'],
  [mb - 1, '1.0 MB'],
  [5.2 * mb, '5.2 MB'],
])('writes %i bytes as %s', (bytes, text) => {
  expect(formatSize(bytes)).toBe(text)
})

it('names the photo as the JPEG it now is', () => {
  expect(['scan.png', 'a.b.JPEG', 'photo', '.png'].map(jpegName)).toEqual([
    'scan.jpg',
    'a.b.jpg',
    'photo.jpg',
    'photo.jpg',
  ])
})
