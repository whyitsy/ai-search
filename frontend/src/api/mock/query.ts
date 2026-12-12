import type { QueryInfo, SearchMode } from '../types'
import { escapeHtml, escapeRegExp } from '@/utils/html'

const STOPWORDS = new Set([
  'a', 'an', 'and', 'are', 'do', 'does', 'for', 'from', 'how', 'i', 'in', 'is',
  'it', 'me', 'my', 'of', 'on', 'or', 'please', 'show', 'that', 'the', 'these',
  'this', 'to', 'we', 'what', 'which', 'with', 'you', 'your',
])

/**
 * Small query rewrite dictionary. It stands in for the backend's LLM expansion
 * so mock mode can demonstrate Chinese question -> English retrieval.
 */
const ZH_EXPANSIONS: Record<string, string[]> = {
  人参: ['ginseng', 'panax ginseng', 'ginsenoside'],
  西洋参: ['american ginseng', 'panax quinquefolius'],
  三七: ['notoginseng', 'panax notoginseng'],
  检测: ['testing', 'analysis', 'assay'],
  检测服务: ['testing service', 'analysis service'],
  分析: ['analysis', 'assay'],
  服务: ['service'],
  产品: ['product'],
  质量: ['quality'],
  农残: ['pesticide residue'],
  农药: ['pesticide'],
  重金属: ['heavy metals'],
  多糖: ['polysaccharide'],
  黄酮: ['flavonoid'],
  提取: ['extract', 'extraction'],
  提取物: ['extract'],
  标准品: ['standard', 'reference standard'],
  对照品: ['reference standard'],
  灵芝: ['reishi', 'ganoderma'],
  枸杞: ['goji', 'lycium'],
  肉桂: ['cinnamon', 'cassia'],
  黄芪: ['astragalus'],
  当归: ['angelica'],
  甘草: ['licorice'],
  菊花: ['chrysanthemum'],
  金银花: ['honeysuckle'],
  姜黄: ['turmeric'],
  红景天: ['rhodiola'],
  虫草: ['cordyceps'],
  茯苓: ['poria'],
  价格: ['price', 'pricing'],
  报价: ['quotation', 'pricing'],
  功效: ['efficacy', 'benefit'],
  指纹图谱: ['fingerprint', 'fingerprinting'],
  微生物: ['microbiological', 'microbiology'],
  稳定性: ['stability'],
  标准化: ['standardization', 'standardized'],
  规格: ['specification'],
}

const EN_EXPANSIONS: Record<string, string[]> = {
  ginseng: ['panax ginseng', 'ginsenoside'],
  'american ginseng': ['panax quinquefolius'],
  notoginseng: ['panax notoginseng'],
  cinnamon: ['cassia', 'cinnamaldehyde'],
  cassia: ['cinnamon', 'cinnamaldehyde'],
  testing: ['analysis', 'assay', 'test'],
  test: ['testing', 'analysis'],
  analysis: ['testing', 'assay'],
  assay: ['analysis', 'testing'],
  pesticide: ['pesticide residue', 'residue'],
  residue: ['pesticide residue'],
  'heavy metals': ['lead', 'cadmium', 'arsenic', 'mercury'],
  reishi: ['ganoderma', 'lingzhi'],
  goji: ['lycium', 'wolfberry'],
  extract: ['extract powder', 'standardized extract'],
  extraction: ['extract'],
  quality: ['quality control', 'specification'],
  standard: ['reference standard'],
  fingerprint: ['fingerprinting'],
  fingerprinting: ['fingerprint'],
  turmeric: ['curcumin'],
  rhodiola: ['salidroside', 'rosavin'],
  astragalus: ['astragaloside'],
  licorice: ['glycyrrhiza'],
  service: ['services', 'testing service'],
  services: ['service', 'testing service'],
  price: ['pricing', 'quotation'],
  efficacy: ['benefit', 'activity'],
}

const CJK = /[\u4e00-\u9fff]/

function uniq(values: string[]): string[] {
  const seen = new Set<string>()
  const out: string[] = []
  for (const value of values) {
    const key = value.trim().toLowerCase()
    if (!key || seen.has(key)) continue
    seen.add(key)
    out.push(value.trim())
  }
  return out
}

export function detectLanguage(query: string): 'zh' | 'en' {
  return CJK.test(query) ? 'zh' : 'en'
}

function latinTokens(query: string): string[] {
  return query
    .toLowerCase()
    .replace(/[^a-z0-9\s-]+/g, ' ')
    .split(/\s+/)
    .map((token) => token.replace(/^-+|-+$/g, ''))
    .filter((token) => token.length > 1 && !STOPWORDS.has(token))
}

function expandEnglish(tokens: string[]): {
  core: string[]
  expansions: string[]
  keywords: string[]
} {
  const core = uniq(tokens).slice(0, 4)
  const related: string[] = []
  for (const token of tokens) {
    const synonyms = EN_EXPANSIONS[token]
    if (synonyms) related.push(...synonyms)
    if (token.endsWith('s') && token.length > 3) related.push(token.slice(0, -1))
  }
  const coreKeys = new Set(core.map((term) => term.toLowerCase()))
  const expansions = uniq(related)
    .filter((term) => !coreKeys.has(term.toLowerCase()))
    .slice(0, 8)
  return {
    core,
    expansions,
    keywords: uniq([...core, ...expansions]).slice(0, 10),
  }
}

function expandChinese(query: string): {
  core: string[]
  expansions: string[]
  keywords: string[]
} {
  const core: string[] = []
  const related: string[] = []
  const meaningful = query.replace(/[，。？！、；：“”‘’（）()!?.,\s]/g, '')
  const matches = Object.keys(ZH_EXPANSIONS)
    .map((key) => ({ key, position: meaningful.indexOf(key) }))
    .filter((match) => match.position >= 0)
    // A longer dictionary phrase such as 检测服务 should suppress 检测/服务.
    .filter(
      (match) =>
        !Object.keys(ZH_EXPANSIONS).some(
          (other) =>
            other.length > match.key.length &&
            meaningful.includes(other) &&
            other.includes(match.key),
        ),
    )
    .sort((a, b) => a.position - b.position || b.key.length - a.key.length)

  for (const { key } of matches) {
    const values = ZH_EXPANSIONS[key]
    if (values.length === 0) continue
    core.push(values[0])
    related.push(...values.slice(1))
  }
  if (matches.length === 0) {
    const chunks = query
      .split(/[^\u4e00-\u9fff]+/)
      .filter((chunk) => chunk.length > 0)
    core.push(...chunks)
  }
  const expansions = uniq(related)
    .filter((term) => !core.includes(term))
    .slice(0, 8)
  return {
    core: uniq(core).slice(0, 4),
    expansions,
    keywords: uniq([...core, ...expansions]).slice(0, 10),
  }
}

export interface QueryExpansion {
  tokens: string[]
  keywords: string[]
  core: string[]
  expansions: string[]
  language: 'zh' | 'en'
}

export function expandQuery(query: string): QueryExpansion {
  const language = detectLanguage(query)
  if (language === 'zh') {
    return { language, tokens: [], ...expandChinese(query) }
  }
  const tokens = latinTokens(query)
  return { language, tokens, ...expandEnglish(tokens) }
}

export function toQueryInfo(original: string, mode: SearchMode): QueryInfo {
  const expansion = expandQuery(original)
  return {
    original,
    detectedLanguage: expansion.language,
    keywords: expansion.keywords,
    core: expansion.core,
    expansions: expansion.expansions,
    mode,
  }
}

export { escapeHtml, escapeRegExp }
