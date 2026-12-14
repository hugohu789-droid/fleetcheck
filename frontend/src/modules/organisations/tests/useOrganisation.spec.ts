import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'

import { getOrganisation } from '../api/organisations'
import { useOrganisation } from '../composables/useOrganisation'
import type { Organisation } from '../types'

vi.mock('../api/organisations', () => ({ getOrganisation: vi.fn() }))
vi.mock('@/shared/api/errors', () => ({
  errorStatus: (error: { status?: number }) => error.status,
}))

// Each call waits until the test answers it.
function answers() {
  const calls: { resolve: (o: Organisation) => void; reject: (e: unknown) => void }[] = []
  vi.mocked(getOrganisation).mockImplementation(
    () => new Promise((resolve, reject) => calls.push({ resolve, reject })),
  )
  return calls
}
const organisation = (name: string) => ({ name }) as unknown as Organisation

describe('useOrganisation', () => {
  it('shows only the latest answer: a slower, earlier one is dropped, also when it fails', async () => {
    const calls = answers()
    const id = ref('a')
    const page = useOrganisation(id)
    id.value = 'b'
    await flushPromises()
    id.value = 'c'
    await flushPromises()

    calls[2]!.resolve(organisation('C'))
    await flushPromises()
    calls[0]!.resolve(organisation('A'))
    calls[1]!.reject(new Error('network'))
    await flushPromises()

    expect(page.organisation.value).toEqual({ name: 'C' })
    expect([page.loading.value, page.failed.value, page.notFound.value]).toEqual([
      false,
      false,
      false,
    ])
  })

  it.each([
    { status: 404, notFound: true },
    { status: 500, notFound: false },
  ])('tells a missing organisation from a failure: $status', async ({ status, notFound }) => {
    const calls = answers()
    const page = useOrganisation(ref('a'))

    calls[0]!.reject({ status })
    await flushPromises()

    expect([page.notFound.value, page.failed.value]).toEqual([notFound, !notFound])
    expect(page.organisation.value).toBeNull()
  })
})
