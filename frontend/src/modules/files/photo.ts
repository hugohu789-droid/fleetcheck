/** Why a chosen file cannot be sent: not a picture FleetCheck takes, or too large even at the lowest quality. */
export class PhotoError extends Error {
  constructor(readonly reason: 'notPicture' | 'tooLarge') {
    super(reason)
  }
}

export const pictureTypes = ['image/jpeg', 'image/png']
const longestSide = 2000
// The small picture of a vehicle's photo (specs/vehicles.md, "Vehicle photos"); the API has the same limit.
const thumbnailSide = 480
const thumbnailBytes = 200 * 1024
// From hardly visible to rough but readable; the first that fits is sent.
const qualities = [0.85, 0.7, 0.5, 0.3]

/**
 * The photo as it is sent: at most 2,000 pixels on its long side and at most `maxBytes`, always a JPEG
 * (specs/maintenance-and-usage.md, "Vehicle log", task 3). Only the pixels are drawn again, turned the right way up,
 * so the place and time stored inside the photo are left out; that is why a small one is also drawn again.
 */
export async function shrinkPhoto(file: Blob, maxBytes: number, side = longestSide): Promise<Blob> {
  if (!pictureTypes.includes(file.type)) throw new PhotoError('notPicture')
  let picture: ImageBitmap
  try {
    picture = await createImageBitmap(file)
  } catch {
    throw new PhotoError('notPicture') // Not a picture inside, whatever its name says.
  }
  try {
    const scale = Math.min(1, side / Math.max(picture.width, picture.height))
    const canvas = document.createElement('canvas')
    canvas.width = Math.max(1, Math.round(picture.width * scale))
    canvas.height = Math.max(1, Math.round(picture.height * scale))
    const context = canvas.getContext('2d')!
    // A JPEG has no transparency: without this the clear parts of a PNG turn black.
    context.fillStyle = 'white'
    context.fillRect(0, 0, canvas.width, canvas.height)
    context.drawImage(picture, 0, 0, canvas.width, canvas.height)
    for (const quality of qualities) {
      const photo = await new Promise<Blob | null>((resolve) =>
        canvas.toBlob(resolve, 'image/jpeg', quality),
      )
      if (photo && photo.size <= maxBytes) return photo
    }
  } finally {
    picture.close()
  }
  throw new PhotoError('tooLarge')
}

/** The small picture, drawn from the photo as it is sent. */
export const makeThumbnail = (photo: Blob) => shrinkPhoto(photo, thumbnailBytes, thumbnailSide)

/** A size as people read it: "640 KB", "5.2 MB". */
export function formatSize(bytes: number): string {
  const kb = Math.max(1, Math.round(bytes / 1024))
  return kb < 1024 ? `${kb} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`
}

/** The name the photo is sent with: its own, ending as the JPEG it now is. */
export const jpegName = (name: string) => `${name.replace(/\.[^.]*$/, '') || 'photo'}.jpg`
