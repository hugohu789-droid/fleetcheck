import type { ApiSchema } from '@/shared/api/types'

/** A receipt or photo as the API lists it (specs/maintenance-and-usage.md, "Vehicle log", task 3). */
export type StoredFile = ApiSchema<'FileResponse'>

/** The log entry or compliance record whose photos the drawer shows. */
export interface FilesOwner {
  kind: 'entry' | 'record'
  id: string
  /** What it is, for the title. */
  name: string
  files: StoredFile[]
  /** Whether the user may add and remove photos; the API decides in the end. */
  canChange: boolean
}

/** The list with the photos of one of its entries or records replaced: a new list, as the pages' lists are shallow. */
export const withFiles = <T extends { id: string; files: StoredFile[] }>(
  items: T[],
  id: string,
  files: StoredFile[],
): T[] => items.map((item) => (item.id === id ? { ...item, files } : item))

/** The API's limit for each entry or record (Domain, `Attachment.MaxPerOwner`). */
export const maxFiles = 5
