import { ref } from 'vue'

/**
 * One write of a vehicle form (specs/vehicles.md, Demo v1, part 2): `saving` is true while it runs, so the
 * form's submit button is disabled and cannot send it twice (docs/frontend.md, Forms). The error is
 * thrown on to the form, which shows it.
 */
export function useVehicleWrite<Args extends unknown[], Result>(
  write: (...args: Args) => Promise<Result>,
) {
  const saving = ref(false)

  async function run(...args: Args): Promise<Result> {
    saving.value = true
    try {
      return await write(...args)
    } finally {
      saving.value = false
    }
  }

  return { saving, run }
}
