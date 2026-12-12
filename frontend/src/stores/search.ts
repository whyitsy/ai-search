import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { isAbortError, search as searchApi } from '@/api/client'
import {
  createEmptyFilters,
  DEFAULT_SEARCH_MODE,
  type SearchFilters,
  type SearchMode,
  type SearchResponse,
} from '@/api/types'

export type SearchStatus = 'idle' | 'loading' | 'success' | 'error'

const PAGE_SIZE = 10

function normalizeFilters(filters: SearchFilters): SearchFilters {
  const next = createEmptyFilters()
  next.contentType = [...filters.contentType]
  next.productCategory = [...filters.productCategory]
  next.detailCategory = [...filters.detailCategory]
  next.characteristic = [...filters.characteristic]
  return next
}

function messageFor(error: unknown): string {
  if (error instanceof Error && error.message) return error.message
  return 'Something went wrong while searching. Please try again.'
}

export const useSearchStore = defineStore('search', () => {
  const query = ref('')
  const mode = ref<SearchMode>(DEFAULT_SEARCH_MODE)
  const filters = ref<SearchFilters>(createEmptyFilters())
  const response = ref<SearchResponse | null>(null)
  const items = ref<SearchResponse['items']>([])
  const status = ref<SearchStatus>('idle')
  const error = ref<string | null>(null)
  const loadingMore = ref(false)
  const loadMoreError = ref<string | null>(null)
  const page = ref(1)

  let controller: AbortController | null = null
  let requestSequence = 0

  const searchId = computed(() => response.value?.searchId ?? '')
  const total = computed(() => response.value?.total ?? 0)
  const tookMs = computed(() => response.value?.tookMs ?? 0)
  const keywords = computed(() => response.value?.query.keywords ?? [])
  const core = computed(() => response.value?.query.core ?? [])
  const expansions = computed(() => response.value?.query.expansions ?? [])
  const detectedLanguage = computed(() => response.value?.query.detectedLanguage ?? '')
  const facets = computed(() => response.value?.facets ?? null)
  const hasMore = computed(
    () => status.value === 'success' && items.value.length < total.value,
  )
  const hasActiveFilters = computed(() =>
    Object.values(filters.value).some((values) => values.length > 0),
  )

  async function run(
    nextQuery: string,
    nextFilters: SearchFilters,
    nextMode: SearchMode = DEFAULT_SEARCH_MODE,
  ): Promise<void> {
    controller?.abort()
    const sequence = ++requestSequence
    query.value = nextQuery.trim()
    mode.value = nextMode
    filters.value = normalizeFilters(nextFilters)
    response.value = null
    items.value = []
    error.value = null
    loadMoreError.value = null
    loadingMore.value = false
    page.value = 1

    if (!query.value) {
      status.value = 'idle'
      return
    }

    status.value = 'loading'
    const localController = new AbortController()
    controller = localController

    try {
      const result = await searchApi(
        {
          q: query.value,
          page: 1,
          size: PAGE_SIZE,
          mode: mode.value,
          filters: filters.value,
        },
        localController.signal,
      )
      if (sequence !== requestSequence) return
      response.value = result
      items.value = result.items
      status.value = 'success'
    } catch (caught) {
      if (sequence !== requestSequence || isAbortError(caught)) return
      status.value = 'error'
      error.value = messageFor(caught)
    }
  }

  async function loadMore(): Promise<void> {
    if (status.value !== 'success' || !response.value || !hasMore.value || loadingMore.value) {
      return
    }
    const sequence = requestSequence
    const nextPage = page.value + 1
    loadingMore.value = true
    loadMoreError.value = null
    const localController = new AbortController()
    controller = localController

    try {
      const result = await searchApi(
        {
          q: query.value,
          page: nextPage,
          size: PAGE_SIZE,
          mode: mode.value,
          filters: filters.value,
        },
        localController.signal,
      )
      if (sequence !== requestSequence || !response.value) return
      page.value = nextPage
      items.value = [...items.value, ...result.items]
      response.value = {
        ...response.value,
        total: result.total,
        tookMs: result.tookMs,
        page: result.page,
        size: result.size,
        facets: result.facets,
        items: items.value,
      }
    } catch (caught) {
      if (sequence !== requestSequence || isAbortError(caught)) return
      loadMoreError.value = messageFor(caught)
    } finally {
      if (sequence === requestSequence) loadingMore.value = false
    }
  }

  function retry(): Promise<void> {
    return run(query.value, filters.value, mode.value)
  }

  function cancel(): void {
    controller?.abort()
    requestSequence += 1
  }

  function reset(): void {
    cancel()
    query.value = ''
    mode.value = DEFAULT_SEARCH_MODE
    filters.value = createEmptyFilters()
    response.value = null
    items.value = []
    status.value = 'idle'
    error.value = null
    loadingMore.value = false
    loadMoreError.value = null
    page.value = 1
  }

  return {
    query,
    mode,
    filters,
    response,
    items,
    status,
    error,
    loadingMore,
    loadMoreError,
    page,
    searchId,
    total,
    tookMs,
    keywords,
    core,
    expansions,
    detectedLanguage,
    facets,
    hasMore,
    hasActiveFilters,
    run,
    loadMore,
    retry,
    cancel,
    reset,
  }
})
