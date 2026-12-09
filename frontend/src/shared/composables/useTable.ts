import { computed, ref, shallowRef, watch } from 'vue'
import { type LocationQuery, useRoute, useRouter } from 'vue-router'

/** A list page's request: paging, sort and the page's own filters (docs/backend.md, Endpoints). */
export interface TableQuery<Filters extends string> {
  page: number
  pageSize: number
  sort: string
  filters: Partial<Record<Filters, string>>
}

export interface TablePage<Row> {
  items: Row[]
  total: number
}

export const pageSizes = [10, 20, 50, 100]
const defaultPageSize = 20

function single(value: LocationQuery[string]): string | undefined {
  const v = Array.isArray(value) ? value[0] : value
  return v === null || v === undefined || v === '' ? undefined : v
}

function positive(value: string | undefined, fallback: number, max = Number.MAX_SAFE_INTEGER) {
  const n = Number(value)
  return Number.isInteger(n) && n >= 1 && n <= max ? n : fallback
}

/**
 * The list page pattern (docs/frontend.md, Pages): paging, sorting and filtering on the server, all of it
 * kept in the URL query, so a list can be bookmarked, shared and restored with the back button. The page
 * gives `load`, which calls its module's API; the table reloads whenever the query changes.
 */
export function useTable<Row, Filters extends string = never>(options: {
  load: (query: TableQuery<Filters>) => Promise<TablePage<Row>>
  defaultSort: string
  filters?: readonly Filters[]
}) {
  const route = useRoute()
  const router = useRouter()
  const filterKeys = options.filters ?? []

  const query = computed<TableQuery<Filters>>(() => ({
    page: positive(single(route.query.page), 1),
    pageSize: positive(single(route.query.pageSize), defaultPageSize, 100),
    sort: single(route.query.sort) ?? options.defaultSort,
    filters: Object.fromEntries(
      filterKeys.flatMap((key) => {
        const value = single(route.query[key])
        return value === undefined ? [] : [[key, value]]
      }),
    ) as Partial<Record<Filters, string>>,
  }))

  const rows = shallowRef<Row[]>([])
  const total = ref(0)
  const loading = ref(false)
  const failed = ref(false)
  // Only the latest request's answer is shown, so a slow earlier answer cannot overwrite a newer one.
  let latest = 0

  async function reload() {
    const request = ++latest
    loading.value = true
    failed.value = false
    try {
      const result = await options.load(query.value)
      if (request === latest) {
        rows.value = result.items
        total.value = result.total
      }
    } catch {
      if (request === latest) {
        failed.value = true
      }
    } finally {
      if (request === latest) {
        loading.value = false
      }
    }
  }

  // Changes the URL query; the watch below reloads. Default values are left out of the URL.
  function update(changes: Record<string, string | number | undefined>) {
    const next: Record<string, string> = {}
    for (const [key, value] of Object.entries({ ...route.query, ...changes })) {
      const v = typeof value === 'number' ? String(value) : single(value as LocationQuery[string])
      if (v !== undefined) next[key] = v
    }
    if (next.page === '1') delete next.page
    if (next.pageSize === String(defaultPageSize)) delete next.pageSize
    if (next.sort === options.defaultSort) delete next.sort
    return router.replace({ query: next })
  }

  watch(
    () => JSON.stringify(query.value),
    () => void reload(),
    { immediate: true },
  )

  return {
    query,
    rows,
    total,
    loading,
    failed,
    reload,
    setPage: (page: number) => update({ page }),
    setPageSize: (pageSize: number) => update({ pageSize, page: 1 }),
    setSort: (sort: string) => update({ sort, page: 1 }),
    // A new filter starts again from the first page.
    setFilter: (key: Filters, value: string | undefined) =>
      update({ [key]: value || undefined, page: 1 }),
  }
}
