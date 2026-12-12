/**
 * Wire types mirroring docs/05-设计思路.md.
 * Keep field names identical to the JSON contract — no renaming in the API layer.
 */

export type ContentType = 'product' | 'service' | 'knowledge'

export const SEARCH_MODES = ['strict', 'balanced', 'broad'] as const

export type SearchMode = (typeof SEARCH_MODES)[number]

export const DEFAULT_SEARCH_MODE: SearchMode = 'balanced'

export const SEARCH_MODE_LABEL: Record<SearchMode, string> = {
  strict: 'Strict',
  balanced: 'Balanced',
  broad: 'Broad',
}

export const SEARCH_MODE_HINT: Record<SearchMode, string> = {
  strict: 'Only results that match every core term',
  balanced: 'Any core term may match; typos and word forms tolerated',
  broad: 'Core and expanded terms both count; widest recall',
}

export function isSearchMode(value: unknown): value is SearchMode {
  return typeof value === 'string' && (SEARCH_MODES as readonly string[]).includes(value)
}

export type FacetGroup =
  | 'contentType'
  | 'productCategory'
  | 'detailCategory'
  | 'characteristic'

export interface FacetBucket {
  key: string
  count: number
}

export type Facets = Record<FacetGroup, FacetBucket[]>

export interface SearchFilters {
  contentType: string[]
  productCategory: string[]
  detailCategory: string[]
  characteristic: string[]
}

export interface SearchItem {
  id: string
  title: string
  url: string
  contentType: ContentType
  catNo?: string
  productCategory?: string
  detailCategory?: string
  characteristic?: string
  /** HTML from Elasticsearch highlight; only `<em>` is allowed by the sanitizer. */
  snippet: string
  highlights?: string[]
}

export interface QueryInfo {
  original: string
  detectedLanguage: string
  /** Compatibility field: core + expansions concatenated. */
  keywords: string[]
  /** Terms that must be considered for retrieval. Optional for older responses. */
  core?: string[]
  /** Rewritten / synonym terms. Optional for older responses. */
  expansions?: string[]
  /** strict | balanced | broad (older responses may contain a mode label). */
  mode: string
}

export interface SearchResponse {
  searchId: string
  query: QueryInfo
  total: number
  tookMs: number
  page: number
  size: number
  items: SearchItem[]
  facets: Facets
}

export interface SearchRequest {
  q: string
  page?: number
  size?: number
  mode?: SearchMode
  filters?: Partial<SearchFilters>
}

export interface SuggestResponse {
  items: string[]
}

export interface Citation {
  n: number
  id: string
  title: string
  url: string
}

export interface AiMeta {
  citations: Citation[]
}

export interface AiUsage {
  prompt?: number
  completion?: number
}

export interface AiDone {
  usage?: AiUsage
  fallback?: boolean
}

export interface FollowUpMessage {
  role: 'user' | 'assistant'
  content: string
}

export interface FollowUpRequest {
  searchId: string
  question: string
  /** At most two completed rounds (4 messages), per contract. */
  history: FollowUpMessage[]
}

export interface ApiErrorBody {
  code: string
  message: string
}

export const EMPTY_FILTERS: SearchFilters = {
  contentType: [],
  productCategory: [],
  detailCategory: [],
  characteristic: [],
}

export const FILTER_PARAM: Record<FacetGroup, string> = {
  contentType: 'content_type',
  productCategory: 'product_category',
  detailCategory: 'detail_category',
  characteristic: 'characteristic',
}

export const FILTER_LABEL: Record<FacetGroup, string> = {
  contentType: 'Content type',
  productCategory: 'Product category',
  detailCategory: 'Detail category',
  characteristic: 'Characteristic',
}

export function createEmptyFilters(): SearchFilters {
  return {
    contentType: [],
    productCategory: [],
    detailCategory: [],
    characteristic: [],
  }
}
