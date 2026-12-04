import { reactive, ref } from 'vue'

import { errorStatus, fieldErrors as apiFieldErrors } from '@/shared/api/errors'

/**
 * Server errors for a form (docs/frontend.md, Forms): a 400's field errors go under the input with that
 * name (matched without case, since the API names them as its C# properties, `Email`), and errors that
 * match no input go to the top of the form.
 */
export function useForm<Field extends string>(fields: readonly Field[]) {
  const fieldErrors = reactive({}) as Partial<Record<Field, string>>
  const formError = ref<string | null>(null)

  function clearErrors() {
    formError.value = null
    for (const field of fields) {
      delete fieldErrors[field]
    }
  }

  /** Shows a 400's errors; returns false for any other error, which the page explains itself. */
  function showServerErrors(error: unknown): boolean {
    if (errorStatus(error) !== 400) {
      return false
    }
    for (const [key, message] of Object.entries(apiFieldErrors(error))) {
      const field = fields.find((f) => f.toLowerCase() === key.toLowerCase())
      if (field) {
        fieldErrors[field] = message
      } else {
        formError.value = message
      }
    }
    return true
  }

  return { fieldErrors, formError, clearErrors, showServerErrors }
}
