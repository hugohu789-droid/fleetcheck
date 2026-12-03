import { usePreferredDark } from '@vueuse/core'
import { defineStore } from 'pinia'
import { computed, ref } from 'vue'

export type ThemePreference = 'system' | 'light' | 'dark'

/**
 * Light or dark theme (NFR-2). Follows the operating system's setting until the user picks a
 * theme with the header switch; the pick is remembered in localStorage. Only the preference is
 * stored there, never tokens or other sensitive data.
 */
export const useThemeStore = defineStore(
  'theme',
  () => {
    const preference = ref<ThemePreference>('system')
    const systemPrefersDark = usePreferredDark()

    const isDark = computed(() =>
      preference.value === 'system' ? systemPrefersDark.value : preference.value === 'dark',
    )

    function setDark(dark: boolean) {
      preference.value = dark ? 'dark' : 'light'
    }

    return { preference, isDark, setDark }
  },
  { persist: { pick: ['preference'] } },
)
