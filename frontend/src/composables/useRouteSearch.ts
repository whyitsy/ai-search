import { computed, nextTick, onScopeDispose, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { LocationQuery } from 'vue-router'
import { useSearchStore } from '@/stores/search'
import {
  createEmptyFilters,
  DEFAULT_SEARCH_MODE,
  FILTER_PARAM,
  type FacetGroup,
  type SearchFilters,
  type SearchMode,
  isSearchMode,
} from '@/api/types'
import { useAiOverview } from './useAiOverview'

function firstValue(value: unknown): string {
  if (Array.isArray(value)) return typeof value[0] === 'string' ? value[0] : ''
  return typeof value === 'string' ? value : ''
}

export function readFilters(query: LocationQuery): SearchFilters {
  const filters = createEmptyFilters()
  for (const group of Object.keys(FILTER_PARAM) as FacetGroup[]) {
    const raw = firstValue(query[FILTER_PARAM[group]])
    if (!raw) continue
    filters[group] = [
      ...new Set(
        raw
          .split(',')
          .map((value) => value.trim())
          .filter(Boolean),
      ),
    ]
  }
  return filters
}

export function buildSearchQuery(
  q: string,
  filters: SearchFilters,
  mode: SearchMode = DEFAULT_SEARCH_MODE,
): Record<string, string> {
  const query: Record<string, string> = { q, mode }
  for (const group of Object.keys(FILTER_PARAM) as FacetGroup[]) {
    if (filters[group].length > 0) {
      query[FILTER_PARAM[group]] = filters[group].join(',')
    }
  }
  return query
}

export function readMode(query: LocationQuery): SearchMode {
  const raw = firstValue(query.mode)
  return isSearchMode(raw) ? raw : DEFAULT_SEARCH_MODE
}

function sameFilters(a: SearchFilters, b: SearchFilters): boolean {
  return (Object.keys(FILTER_PARAM) as FacetGroup[]).every(
    (group) => a[group].join('\u0000') === b[group].join('\u0000'),
  )
}

export function useRouteSearch() {
  const route = useRoute()
  const router = useRouter()
  const store = useSearchStore()
  const ai = useAiOverview()
  const highlightedId = ref<string | null>(null)
  let highlightTimer: number | undefined

  const routeFilters = computed(() => readFilters(route.query))
  const routeMode = computed(() => readMode(route.query))
  const mockAiFail = computed(() => firstValue(route.query.mockAi) === 'error')
  const isEmbed = computed(() => route.name === 'embed')

  watch(
    () => route.fullPath,
    () => {
      const q = firstValue(route.query.q).trim()
      if (!q) {
        store.reset()
        ai.reset()
        return
      }
      const filters = readFilters(route.query)
      void store.run(q, filters, readMode(route.query))
    },
    { immediate: true },
  )

  watch(
    [() => store.searchId, () => store.status, () => store.total],
    ([searchId, status, total]) => {
      if (status === 'success' && searchId && total > 0) {
        ai.start(searchId, { mockFail: mockAiFail.value })
      } else if (status !== 'success' || total === 0) {
        ai.reset()
      }
    },
  )

  function submitSearch(rawQuery: string): void {
    const q = rawQuery.trim()
    if (!q) return
    const filters = createEmptyFilters()
    if (route.name === 'search' || route.name === 'embed') {
      if (firstValue(route.query.q).trim() === q && !store.hasActiveFilters) {
        void store.run(q, filters, routeMode.value)
        return
      }
      void router.push({
        path: route.path,
        query: buildSearchQuery(q, filters, routeMode.value),
      })
      return
    }
    void router.push({
      path: '/search',
      query: buildSearchQuery(q, filters, DEFAULT_SEARCH_MODE),
    })
  }

  function setFilters(nextFilters: SearchFilters): void {
    if (sameFilters(routeFilters.value, nextFilters)) return
    const q = firstValue(route.query.q).trim() || store.query
    if (!q) return
    void router.replace({
      path: route.path,
      query: buildSearchQuery(q, nextFilters, routeMode.value),
    })
  }

  function setMode(nextMode: SearchMode): void {
    if (nextMode === routeMode.value) return
    const q = firstValue(route.query.q).trim() || store.query
    if (!q) return
    void router.replace({
      path: route.path,
      query: buildSearchQuery(q, routeFilters.value, nextMode),
    })
  }

  function toggleFilter(group: FacetGroup, key: string): void {
    const next: SearchFilters = {
      contentType: [...routeFilters.value.contentType],
      productCategory: [...routeFilters.value.productCategory],
      detailCategory: [...routeFilters.value.detailCategory],
      characteristic: [...routeFilters.value.characteristic],
    }
    const values = next[group]
    next[group] = values.includes(key)
      ? values.filter((value) => value !== key)
      : [...values, key]
    setFilters(next)
  }

  function clearFilters(): void {
    setFilters(createEmptyFilters())
  }

  function loadMore(): void {
    void store.loadMore()
  }

  function retry(): void {
    void store.retry()
  }

  async function jumpToCitation(n: number): Promise<void> {
    const citation = ai.citations.value.find((entry) => entry.n === n)
    if (!citation) return
    await nextTick()
    const element = document.getElementById(`result-${citation.id}`)
    if (!element) return
    highlightedId.value = citation.id
    element.scrollIntoView({ behavior: 'smooth', block: 'center' })
    if (highlightTimer !== undefined) window.clearTimeout(highlightTimer)
    highlightTimer = window.setTimeout(() => {
      highlightedId.value = null
    }, 2000)
  }

  function startNewSession(): void {
    const q = store.query || firstValue(route.query.q).trim()
    if (!q) return
    void store.run(q, routeFilters.value, routeMode.value)
  }

  onScopeDispose(() => {
    if (highlightTimer !== undefined) window.clearTimeout(highlightTimer)
    store.cancel()
  })

  return {
    route,
    routeFilters,
    routeMode,
    store,
    ai,
    highlightedId,
    isEmbed,
    submitSearch,
    setFilters,
    setMode,
    toggleFilter,
    clearFilters,
    loadMore,
    retry,
    jumpToCitation,
    startNewSession,
  }
}
