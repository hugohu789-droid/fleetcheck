import { http } from '@/shared/api/http'

import type { FilesOwner, StoredFile } from '../types'

const owners = { entry: 'log-entries', record: 'compliance-records', vehicle: 'vehicles' } as const
const path = (id: string) => `/api/files/${encodeURIComponent(id)}`
// A photo of some MB on a slow mobile connection takes longer than the client's 15 seconds.
const timeout = 120_000

export async function addFile(
  owner: Pick<FilesOwner, 'kind' | 'id'>,
  photo: Blob,
  name: string,
  thumbnail?: Blob,
): Promise<StoredFile> {
  const form = new FormData()
  form.append('file', photo, name)
  if (thumbnail) form.append('thumbnail', thumbnail, name)
  const { data } = await http.post<StoredFile>(
    `/api/${owners[owner.kind]}/${encodeURIComponent(owner.id)}/files`,
    form,
    { timeout },
  )
  return data
}

/** The picture itself, or the small one of a vehicle's photo. Read through the client, as an `<img>` cannot send the access token. */
export async function openFile(id: string, size?: 'small'): Promise<Blob> {
  const { data } = await http.get<Blob>(path(id), {
    params: { size },
    responseType: 'blob',
    timeout,
  })
  return data
}

export async function removeFile(id: string): Promise<void> {
  await http.post(`${path(id)}/remove`)
}
