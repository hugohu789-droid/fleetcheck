import type { FormRules } from 'naive-ui'
import { reactive } from 'vue'

import { today } from '@/shared/utils/dates'

import { chosen, optional, requiredText, rule, wholeNumber } from '../forms'
import { limits, type Vehicle } from '../types'

type Translate = (key: string, values?: Record<string, unknown>) => string

/** The vehicle form's fields, as `useForm` names them: the request's (`rowVersion` for a stale edit). */
export const vehicleFormFields = [
  'plate',
  'vin',
  'make',
  'model',
  'year',
  'jurisdictionCode',
  'use',
  'gvmKg',
  'fuelType',
  'firstRegisteredNz',
  'firstRegisteredAnywhere',
  'operationalStatus',
  'rowVersion',
] as const

/**
 * The state and rules of the add and edit vehicle form (specs/vehicles.md, Demo v1, part 2): what the
 * inputs hold, filling them from a vehicle, the facts as the API takes them, and the same rules as the
 * API's VehicleFieldsValidator (docs/frontend.md, Forms).
 */
export function useVehicleForm(t: Translate, now: () => string = () => today()) {
  const form = reactive({
    plate: '',
    vin: '',
    make: '',
    model: '',
    year: null as number | null,
    jurisdictionCode: 'NZ' as string | null,
    use: null as string | null,
    gvmKg: null as number | null,
    fuelType: null as string | null,
    firstRegisteredNz: null as string | null,
    firstRegisteredAnywhere: null as string | null,
    operationalStatus: 'in_service' as string | null,
  })

  /** Starts from the vehicle (editing), or empty, in New Zealand and in service (adding). */
  function fill(vehicle?: Vehicle | null) {
    Object.assign(form, {
      plate: vehicle?.plate ?? '',
      vin: vehicle?.vin ?? '',
      make: vehicle?.make ?? '',
      model: vehicle?.model ?? '',
      // The contract types integers as number or string.
      year: vehicle ? Number(vehicle.year) : null,
      jurisdictionCode: vehicle?.jurisdictionCode ?? 'NZ',
      use: vehicle?.use ?? null,
      gvmKg: vehicle ? Number(vehicle.gvmKg) : null,
      fuelType: vehicle?.fuelType ?? null,
      firstRegisteredNz: vehicle?.firstRegisteredNz ?? null,
      firstRegisteredAnywhere: vehicle?.firstRegisteredAnywhere ?? null,
      operationalStatus: 'in_service',
    })
  }

  /** The facts as both requests take them: text trimmed, a blank VIN as none. */
  function facts() {
    return {
      plate: form.plate.trim(),
      vin: optional(form.vin),
      make: form.make.trim(),
      model: form.model.trim(),
      year: form.year,
      jurisdictionCode: form.jurisdictionCode,
      use: form.use,
      gvmKg: form.gvmKg,
      fuelType: form.fuelType,
      firstRegisteredNz: form.firstRegisteredNz,
      firstRegisteredAnywhere: form.firstRegisteredAnywhere,
    }
  }

  // Next year is allowed: a new model year is sold before its year starts.
  const maxYear = () => Number(now().slice(0, 4)) + 1
  const rules: FormRules = {
    plate: [requiredText(t, limits.plate)],
    vin: [
      rule<string>((value) =>
        [0, limits.vin].includes(value.trim().length)
          ? null
          : t('vehicles.write.vinLength', { length: limits.vin }),
      ),
    ],
    make: [requiredText(t, limits.makeModel)],
    model: [requiredText(t, limits.makeModel)],
    year: [wholeNumber(t, limits.minYear, maxYear)],
    jurisdictionCode: [chosen(t)],
    use: [chosen(t)],
    gvmKg: [wholeNumber(t, 1, () => limits.maxGvmKg)],
    fuelType: [chosen(t)],
    operationalStatus: [chosen(t)],
  }

  return { form, fill, facts, rules }
}
