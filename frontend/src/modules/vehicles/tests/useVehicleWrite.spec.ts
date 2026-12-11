import { describe, expect, it } from 'vitest'

import { useVehicleWrite } from '../composables/useVehicleWrite'

describe('useVehicleWrite', () => {
  it('is saving only while the write runs, and gives its answer', async () => {
    let finish: (value: string) => void = () => {}
    const { saving, run } = useVehicleWrite(
      (id: string) => new Promise<string>((resolve) => (finish = () => resolve(`saved ${id}`))),
    )

    expect(saving.value).toBe(false)
    const result = run('v1')
    expect(saving.value).toBe(true)
    finish('')
    expect(await result).toBe('saved v1')
    expect(saving.value).toBe(false)
  })

  it('stops saving after a failed write and throws its error on to the form', async () => {
    const refused = new Error('refused')
    const { saving, run } = useVehicleWrite(() => Promise.reject(refused))

    await expect(run()).rejects.toBe(refused)
    expect(saving.value).toBe(false)
  })
})
