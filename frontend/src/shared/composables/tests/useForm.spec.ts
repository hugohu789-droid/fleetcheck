import { http as mock, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'
import { afterAll, beforeAll, describe, expect, it } from 'vitest'

import { http } from '@/shared/api/http'
import { useForm } from '@/shared/composables/useForm'

// Real failed calls through the shared client, so the errors are what pages get.
const server = setupServer()

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterAll(() => server.close())

async function failure(status: number, body: Record<string, unknown> = {}) {
  server.use(mock.post('/api/form', () => HttpResponse.json(body, { status })))
  return http.post('/api/form').then(
    () => {
      throw new Error('expected a failure')
    },
    (error: unknown) => error,
  )
}

describe('useForm', () => {
  it('puts a 400 field error under the input with that name, whatever its case', async () => {
    const form = useForm(['email', 'password'] as const)

    const shown = form.showServerErrors(
      await failure(400, { errors: { Email: ['Email is not valid.', 'Second'] } }),
    )

    expect(shown).toBe(true)
    expect(form.fieldErrors.email).toBe('Email is not valid.')
    expect(form.fieldErrors.password).toBeUndefined()
    expect(form.formError.value).toBeNull()
  })

  it('puts an error that matches no input at the top of the form', async () => {
    const form = useForm(['email'] as const)

    form.showServerErrors(await failure(400, { errors: { Organisation: ['Not allowed.'] } }))

    expect(form.formError.value).toBe('Not allowed.')
  })

  it('leaves anything that is not a 400 to the page', async () => {
    const form = useForm(['email'] as const)

    expect(form.showServerErrors(await failure(500))).toBe(false)
    expect(form.showServerErrors(new Error('network'))).toBe(false)
    expect(form.formError.value).toBeNull()
  })

  it('clears every error', async () => {
    const form = useForm(['email'] as const)
    form.showServerErrors(await failure(400, { errors: { Email: ['x'], Other: ['y'] } }))

    form.clearErrors()

    expect(form.fieldErrors.email).toBeUndefined()
    expect(form.formError.value).toBeNull()
  })
})
