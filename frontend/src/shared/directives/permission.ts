import { shallowRef, watchEffect, type Directive, type ShallowRef } from 'vue'

type Codes = string | readonly string[]

declare module 'vue' {
  interface GlobalDirectives {
    vPermission: Directive<HTMLElement, Codes>
  }
}

/**
 * v-permission="'vehicle:write'" (or a list: any one is enough) hides an element, usually a button, from a
 * user without the permission, and shows it again when the permissions change (sign-in, sign-out). It is
 * for clarity only: the API checks every request (CLAUDE.md, Permissions). `has` comes from the auth
 * store, given by `appDirectives` in app/directives.ts (installed by main.ts), as shared code does not
 * import a module.
 */
export function createPermissionDirective(
  has: (code: string) => boolean,
): Directive<HTMLElement, Codes> {
  const state = new WeakMap<HTMLElement, { codes: ShallowRef<Codes>; stop: () => void }>()

  function apply(el: HTMLElement, codes: Codes) {
    const list = typeof codes === 'string' ? [codes] : codes
    // An empty list needs no permission, as in the menu and the route guard (app/menu.ts, allows).
    el.style.display = list.length === 0 || list.some((code) => has(code)) ? '' : 'none'
  }

  return {
    mounted(el, binding) {
      const codes = shallowRef(binding.value)
      // Re-runs when the permissions (read inside `has`) or the codes change.
      const stop = watchEffect(() => apply(el, codes.value))
      state.set(el, { codes, stop })
    },
    updated(el, binding) {
      const current = state.get(el)
      if (current) {
        current.codes.value = binding.value
        // A re-render may have rewritten the element's style; set it again.
        apply(el, binding.value)
      }
    },
    unmounted(el) {
      state.get(el)?.stop()
      state.delete(el)
    },
  }
}
