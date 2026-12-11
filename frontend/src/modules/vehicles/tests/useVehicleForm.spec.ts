import { describe, expect, it } from 'vitest'
import type { FormItemRule } from 'naive-ui'

import { useVehicleForm } from '../composables/useVehicleForm'
import { vehicle } from './vehicleTestApp'

const t = (key: string, values?: Record<string, unknown>) =>
  values ? `${key} ${JSON.stringify(values)}` : key

/** The first message a field's rules give for `value`, or null when they all pass. */
function check(rules: FormItemRule[], value: unknown): string | null {
  for (const r of rules) {
    const result = (r.validator as (rule: FormItemRule, value: unknown) => true | Error)(r, value)
    if (result instanceof Error) return result.message
  }
  return null
}

describe('useVehicleForm', () => {
  it('fills from a vehicle, and sends its facts trimmed with a blank VIN as none', () => {
    const { form, fill, facts } = useVehicleForm(t)
    fill(vehicle({ year: '2019' as unknown as number }))
    expect(form.plate).toBe('KFT101')
    expect(form.year).toBe(2019)

    form.make = '  Isuzu '
    form.vin = '   '
    expect(facts()).toMatchObject({
      plate: 'KFT101',
      make: 'Isuzu',
      vin: null,
      year: 2019,
      use: 'commercial',
    })
    expect(facts()).not.toHaveProperty('operationalStatus')
  })

  it('starts a new vehicle empty, in New Zealand and in service', () => {
    const { form, fill } = useVehicleForm(t)
    form.plate = 'OLD'
    fill(null)
    expect([form.plate, form.jurisdictionCode, form.operationalStatus, form.year]).toEqual([
      '',
      'NZ',
      'in_service',
      null,
    ])
  })

  it("has the API's limits, with next year from today's date", () => {
    const { rules } = useVehicleForm(t, () => '2026-12-31')
    const year = rules.year as FormItemRule[]
    expect(check(year, 2027)).toBeNull()
    expect(check(year, 2028)).toBe('vehicles.write.range {"min":1900,"max":2027}')
    expect(check(year, 1899)).toBe('vehicles.write.range {"min":1900,"max":2027}')
    expect(check(year, null)).toBe('vehicles.write.required')
    expect(check(rules.plate as FormItemRule[], ' '.repeat(3))).toBe('vehicles.write.required')
    expect(check(rules.plate as FormItemRule[], 'A'.repeat(11))).toBe(
      'vehicles.write.tooLong {"max":10}',
    )
    expect(check(rules.vin as FormItemRule[], '')).toBeNull()
    expect(check(rules.vin as FormItemRule[], 'A'.repeat(17))).toBeNull()
    expect(check(rules.vin as FormItemRule[], 'A'.repeat(16))).toBe(
      'vehicles.write.vinLength {"length":17}',
    )
    expect(check(rules.gvmKg as FormItemRule[], 100_000)).toBeNull()
    expect(check(rules.gvmKg as FormItemRule[], 0)).toBe(
      'vehicles.write.range {"min":1,"max":100000}',
    )
  })
})
