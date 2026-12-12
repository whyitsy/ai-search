import type {
  Citation,
  FacetBucket,
  Facets,
  FacetGroup,
  SearchFilters,
  SearchItem,
  SearchMode,
  SearchRequest,
  SearchResponse,
} from '../types'
import { createEmptyFilters, DEFAULT_SEARCH_MODE, isSearchMode } from '../types'
import { MOCK_CONTENT_TYPE_LABEL, MOCK_DOCS } from './docs'
import type { MockDoc } from './model'
import { expandQuery, toQueryInfo } from './query'
import { escapeHtml, escapeRegExp } from '@/utils/html'

export interface MockSession {
  searchId: string
  query: ReturnType<typeof toQueryInfo>
  docs: MockDoc[]
  items: SearchItem[]
  total: number
  tookMs: number
}

const sessions = new Map<string, MockSession>()

function delay(ms: number, signal?: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) {
      reject(new DOMException('Aborted', 'AbortError'))
      return
    }
    const timer = window.setTimeout(() => {
      signal?.removeEventListener('abort', onAbort)
      resolve()
    }, ms)
    const onAbort = (): void => {
      window.clearTimeout(timer)
      reject(new DOMException('Aborted', 'AbortError'))
    }
    signal?.addEventListener('abort', onAbort, { once: true })
  })
}

function countOccurrences(haystack: string, needle: string): number {
  if (!needle) return 0
  let count = 0
  let index = haystack.indexOf(needle)
  while (index !== -1) {
    count += 1
    index = haystack.indexOf(needle, index + needle.length)
  }
  return count
}

interface ScoredDoc {
  doc: MockDoc
  score: number
  matched: string[]
  qualifies: boolean
}

interface TermHit {
  term: string
  score: number
}

function termScore(doc: MockDoc, keyword: string): number {
  const needle = keyword.toLowerCase()
  if (needle.length < 2) return 0
  const title = doc.title.toLowerCase()
  const meta = [
    doc.catNo ?? '',
    doc.productCategory ?? '',
    doc.detailCategory ?? '',
    doc.characteristic ?? '',
    MOCK_CONTENT_TYPE_LABEL[doc.contentType] ?? doc.contentType,
  ]
    .join(' ')
    .toLowerCase()
  const body = doc.body.toLowerCase()
  let score = 0
  if (title.includes(needle)) score += 8
  if (meta.includes(needle)) score += 4
  const occurrences = countOccurrences(body, needle)
  if (occurrences > 0) score += Math.min(occurrences, 5) * 1.5
  return score
}

function findHits(doc: MockDoc, terms: string[]): TermHit[] {
  const hits: TermHit[] = []
  for (const term of terms) {
    const score = termScore(doc, term)
    if (score > 0) hits.push({ term: term.toLowerCase(), score })
  }
  return hits
}

function scoreDoc(
  doc: MockDoc,
  core: string[],
  expansions: string[],
  mode: SearchMode,
): ScoredDoc {
  const coreHits = findHits(doc, core)
  const expansionHits = findHits(doc, expansions)

  let qualifies = false
  if (core.length === 0) {
    qualifies = expansionHits.length > 0
  } else if (mode === 'strict') {
    qualifies = coreHits.length === core.length
  } else if (mode === 'balanced') {
    qualifies = coreHits.length > 0
  } else {
    qualifies = coreHits.length > 0 || expansionHits.length > 0
  }

  if (!qualifies) {
    return { doc, score: 0, matched: [], qualifies: false }
  }

  const scoredTerms =
    mode === 'strict' && core.length > 0 ? coreHits : [...coreHits, ...expansionHits]
  const matched = scoredTerms.map((hit) => hit.term)
  const score = scoredTerms.reduce((total, hit) => total + hit.score, 0)
  return { doc, score, matched, qualifies: true }
}

function escapeForEm(value: string, keywords: string[]): string {
  const escaped = escapeHtml(value)
  const needles = keywords
    .filter((keyword) => keyword.length > 1)
    .sort((a, b) => b.length - a.length)
  if (needles.length === 0) return escaped
  const pattern = new RegExp(`(${needles.map(escapeRegExp).join('|')})`, 'gi')
  return escaped.replace(pattern, '<em>$1</em>')
}

function splitSentences(text: string): string[] {
  return text
    .split(/(?<=[.!?])\s+/)
    .map((sentence) => sentence.trim())
    .filter(Boolean)
}

function buildSnippet(doc: MockDoc, matched: string[]): { snippet: string; highlights: string[] } {
  const sentences = splitSentences(doc.body)
  const scored = sentences
    .map((sentence, index) => {
      const lower = sentence.toLowerCase()
      const hits = matched.reduce(
        (total, keyword) => total + countOccurrences(lower, keyword),
        0,
      )
      return { sentence, index, hits }
    })
    .sort((a, b) => b.hits - a.hits || a.index - b.index)

  const best = scored[0]
  const picked = best && best.hits > 0
    ? sentences.slice(best.index, best.index + 2).join(' ')
    : sentences.slice(0, 2).join(' ')
  const trimmed = picked.length > 320 ? `${picked.slice(0, 317).trimEnd()}…` : picked
  const highlights = scored
    .filter((entry) => entry.hits > 0)
    .slice(0, 2)
    .map((entry) => escapeForEm(entry.sentence, matched))

  return {
    snippet: escapeForEm(trimmed, matched),
    highlights,
  }
}

function toSearchItem(scored: ScoredDoc): SearchItem {
  const { doc, matched } = scored
  const { snippet, highlights } = buildSnippet(doc, matched)
  return {
    id: doc.id,
    title: doc.title,
    url: doc.url,
    contentType: doc.contentType as SearchItem['contentType'],
    catNo: doc.catNo,
    productCategory: doc.productCategory,
    detailCategory: doc.detailCategory,
    characteristic: doc.characteristic,
    snippet,
    highlights,
  }
}

function normalizeFilters(filters?: Partial<SearchFilters>): SearchFilters {
  const base = createEmptyFilters()
  if (!filters) return base
  for (const group of Object.keys(base) as FacetGroup[]) {
    const values = filters[group]
    if (Array.isArray(values)) base[group] = values.filter(Boolean)
  }
  return base
}

function docMatches(doc: MockDoc, filters: SearchFilters): boolean {
  if (filters.contentType.length > 0 && !filters.contentType.includes(doc.contentType)) {
    return false
  }
  if (
    filters.productCategory.length > 0 &&
    !filters.productCategory.includes(doc.productCategory ?? '')
  ) {
    return false
  }
  if (
    filters.detailCategory.length > 0 &&
    !filters.detailCategory.includes(doc.detailCategory ?? '')
  ) {
    return false
  }
  if (
    filters.characteristic.length > 0 &&
    !filters.characteristic.includes(doc.characteristic ?? '')
  ) {
    return false
  }
  return true
}

const GROUP_VALUES: Record<FacetGroup, (doc: MockDoc) => string | undefined> = {
  contentType: (doc) => doc.contentType,
  productCategory: (doc) => doc.productCategory,
  detailCategory: (doc) => doc.detailCategory,
  characteristic: (doc) => doc.characteristic,
}

function buildFacets(matchedDocs: MockDoc[], filters: SearchFilters): Facets {
  const facets = {
    contentType: [] as FacetBucket[],
    productCategory: [] as FacetBucket[],
    detailCategory: [] as FacetBucket[],
    characteristic: [] as FacetBucket[],
  }

  for (const group of Object.keys(GROUP_VALUES) as FacetGroup[]) {
    const withoutSelf: SearchFilters = { ...filters, [group]: [] }
    const counts = new Map<string, number>()
    for (const doc of matchedDocs) {
      if (!docMatches(doc, withoutSelf)) continue
      const value = GROUP_VALUES[group](doc)
      if (!value) continue
      counts.set(value, (counts.get(value) ?? 0) + 1)
    }
    const buckets = [...counts.entries()]
      .map(([key, count]) => ({ key, count }))
      .sort((a, b) => b.count - a.count || a.key.localeCompare(b.key))
      .slice(0, 12)
    for (const selected of filters[group]) {
      if (!buckets.some((bucket) => bucket.key === selected)) {
        buckets.push({ key: selected, count: 0 })
      }
    }
    facets[group] = buckets
  }
  return facets
}

function makeSearchId(): string {
  return `mock_${Date.now().toString(36)}_${Math.random().toString(36).slice(2, 8)}`
}

export async function mockSearch(
  request: SearchRequest,
  signal?: AbortSignal,
): Promise<SearchResponse> {
  await delay(260 + Math.round(Math.random() * 160), signal)

  const mode = isSearchMode(request.mode) ? request.mode : DEFAULT_SEARCH_MODE
  const query = toQueryInfo(request.q, mode)
  const filters = normalizeFilters(request.filters)
  const expansion = expandQuery(request.q)
  const size = Math.min(Math.max(request.size ?? 10, 1), 50)
  const page = Math.max(request.page ?? 1, 1)

  const scored = MOCK_DOCS
    .map((doc) => scoreDoc(doc, expansion.core, expansion.expansions, mode))
    .filter((entry) => entry.qualifies && entry.score > 0)
    .filter((entry) => docMatches(entry.doc, filters))
    .sort((a, b) => b.score - a.score || a.doc.title.localeCompare(b.doc.title))

  const total = scored.length
  const items = scored.slice((page - 1) * size, page * size).map(toSearchItem)
  const tookMs = 24 + Math.round(Math.random() * 48)
  const allItems = scored.map(toSearchItem)
  const searchId = makeSearchId()

  sessions.set(searchId, {
    searchId,
    query,
    docs: scored.map((entry) => entry.doc),
    items: allItems,
    total,
    tookMs,
  })
  // Keep mock memory bounded.
  if (sessions.size > 20) {
    const oldest = sessions.keys().next().value
    if (oldest) sessions.delete(oldest)
  }

  return {
    searchId,
    query,
    total,
    tookMs,
    page,
    size,
    items,
    facets: buildFacets(scored.map((entry) => entry.doc), filters),
  }
}

export function mockSuggest(query: string): string[] {
  const needle = query.trim().toLowerCase()
  if (!needle) return []
  const starts: string[] = []
  const contains: string[] = []
  for (const doc of MOCK_DOCS) {
    const title = doc.title.toLowerCase()
    if (title.startsWith(needle)) starts.push(doc.title)
    else if (title.includes(needle)) contains.push(doc.title)
    if (starts.length >= 5) break
  }
  return [...starts, ...contains].slice(0, 5)
}

export function getSession(searchId: string): MockSession | undefined {
  return sessions.get(searchId)
}

export function citationsFor(session: MockSession): Citation[] {
  return session.items.slice(0, 5).map((item, index) => ({
    n: index + 1,
    id: item.id,
    title: item.title,
    url: item.url,
  }))
}
