import type { HTMLAttributes } from 'vue'

// Dropdown options take their element's attributes in `props`; Vue's attribute type has no data-*.
export const testId = (id: string, extra: HTMLAttributes = {}): HTMLAttributes =>
  ({ 'data-test': id, ...extra }) as HTMLAttributes
