import { vi } from 'vitest'

/**
 * jsdom draws nothing, so the browser's picture functions are replaced: a picture of `width` × `height` whose JPEG is
 * `bytes(quality)` long. The real ones are used in the browser (docs/design-system.md, section 8).
 */
export function fakePicture(
  width: number,
  height: number,
  bytes: (quality: number) => number = () => 1000,
) {
  const drawn: { width: number; height: number }[] = []
  const qualities: number[] = []
  vi.stubGlobal(
    'createImageBitmap',
    vi.fn(async () => ({ width, height, close: () => {} })),
  )
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({
    fillRect: () => {},
    drawImage: (_picture: unknown, _x: number, _y: number, w: number, h: number) =>
      drawn.push({ width: w, height: h }),
  } as unknown as null)
  vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation((done, type, quality) => {
    qualities.push(quality as number)
    done(new Blob([new Uint8Array(bytes(quality as number))], { type }))
  })
  return { drawn, qualities }
}
