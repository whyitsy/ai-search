import type {
  ApiErrorBody,
  Citation,
  FacetGroup,
  FollowUpRequest,
  SearchRequest,
  SearchResponse,
  SuggestResponse,
} from './types'
import { DEFAULT_SEARCH_MODE, FILTER_PARAM } from './types'
import { openEventSource, streamPost, type SseHandle, type SseHandlers } from './sse'
import { mockFollowUp, mockOverview, mockSearch, mockSuggest } from './mock'

export const USE_MOCK = import.meta.env.VITE_USE_MOCK === '1'

const API_BASE = (import.meta.env.VITE_API_BASE ?? '').replace(/\/+$/, '')

function apiUrl(path: string): string {
  return `${API_BASE}${path}`
}

export class ApiError extends Error {
  readonly code: string
  readonly status: number

  constructor(message: string, code = 'request_failed', status = 0) {
    super(message)
    this.name = 'ApiError'
    this.code = code
    this.status = status
  }
}

function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error
  if (error instanceof Error) {
    const code = (error as Error & { code?: string }).code ?? 'request_failed'
    const status = (error as Error & { status?: number }).status ?? 0
    return new ApiError(error.message, code, status)
  }
  return new ApiError('Unexpected request failure.')
}

export function isAbortError(error: unknown): boolean {
  return (
    (error instanceof DOMException && error.name === 'AbortError') ||
    (error instanceof Error && error.name === 'AbortError')
  )
}

async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(apiUrl(path), {
    headers: { Accept: 'application/json' },
    signal,
  })
  if (!response.ok) {
    let body: Partial<ApiErrorBody> = {}
    try {
      body = (await response.json()) as ApiErrorBody
    } catch {
      /* keep generic message */
    }
    throw new ApiError(
      body.message ?? `Request failed with status ${response.status}`,
      body.code ?? 'http_error',
      response.status,
    )
  }
  return (await response.json()) as T
}

function buildSearchParams(request: SearchRequest): URLSearchParams {
  const params = new URLSearchParams({
    q: request.q,
    page: String(request.page ?? 1),
    size: String(request.size ?? 10),
    mode: request.mode ?? DEFAULT_SEARCH_MODE,
  })
  const filters = request.filters
  if (filters) {
    for (const group of Object.keys(FILTER_PARAM) as FacetGroup[]) {
      const values = filters[group]
      if (values && values.length > 0) {
        params.set(FILTER_PARAM[group], values.join(','))
      }
    }
  }
  return params
}

export async function search(
  request: SearchRequest,
  signal?: AbortSignal,
): Promise<SearchResponse> {
  if (USE_MOCK) return mockSearch(request, signal)
  return getJson<SearchResponse>(`/api/search?${buildSearchParams(request)}`, signal)
}

export async function suggest(query: string, signal?: AbortSignal): Promise<SuggestResponse> {
  const trimmed = query.trim()
  if (!trimmed) return { items: [] }
  if (USE_MOCK) return { items: mockSuggest(trimmed) }
  try {
    return await getJson<SuggestResponse>(
      `/api/search/suggest?q=${encodeURIComponent(trimmed)}`,
      signal,
    )
  } catch (error) {
    if (isAbortError(error)) throw error
    // Suggestions are best-effort; the contract asks for an empty array on failure.
    return { items: [] }
  }
}

export interface AiOverviewOptions {
  /** Demo-only switch used by `?mockAi=error` to exercise the fallback UI. */
  mockFail?: boolean
}

/** Opens the GET SSE stream for the AI overview. */
export function overview(
  searchId: string,
  handlers: SseHandlers,
  options: AiOverviewOptions = {},
): SseHandle {
  if (USE_MOCK) {
    return mockOverview(searchId, handlers, { fail: options.mockFail })
  }
  return openEventSource(
    apiUrl(`/api/ai/overview?searchId=${encodeURIComponent(searchId)}`),
    handlers,
  )
}

/** Opens the POST fetch-stream for a follow-up question. */
export function followUp(payload: FollowUpRequest, handlers: SseHandlers): SseHandle {
  if (USE_MOCK) return mockFollowUp(payload, handlers)

  const controller = new AbortController()
  streamPost(apiUrl('/api/ai/followup'), payload, handlers, controller.signal).catch((error) => {
    if (controller.signal.aborted) return
    const apiError = toApiError(error)
    handlers.onError?.({ code: apiError.code, message: apiError.message })
  })
  return { close: () => controller.abort() }
}

export type { Citation, SseHandle, SseHandlers }
