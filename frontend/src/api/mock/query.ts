import type { QueryInfo } from '../types'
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

function expandEnglish(tokens: string[]): string[] {
  const keywords: string[] = []
  for (const token of tokens) {
    keywords.push(token)
    const related = EN_EXPANSIONS[token]
    if (related) keywords.push(...related)
    if (token.endsWith('s') && token.length > 3) keywords.push(token.slice(0, -1))
  }
  return uniq(keywords).slice(0, 8)
}

function expandChinese(query: string): string[] {
  const keywords: string[] = []
  const meaningful = query.replace(/[，。？！、；：“”‘’（）()!?.,\s]/g, '')
  // Prefer dictionary words found anywhere in the (unsegmented) Chinese query.
  const found = Object.keys(ZH_EXPANSIONS)
    .filter((key) => meaningful.includes(key))
    .sort((a, b) => b.length - a.length)

  for (const key of found) {
    keywords.push(...ZH_EXPANSIONS[key])
  }
  if (found.length === 0) {
    const chunks = query
      .split(/[^\u4e00-\u9fff]+/)
      .filter((chunk) => chunk.length > 0)
    keywords.push(...chunks)
  }
  return uniq(keywords).slice(0, 8)
}

export interface QueryExpansion {
  tokens: string[]
  keywords: string[]
  language: 'zh' | 'en'
}

export function expandQuery(query: string): QueryExpansion {
  const language = detectLanguage(query)
  if (language === 'zh') {
    return { language, tokens: [], keywords: expandChinese(query) }
  }
  const tokens = latinTokens(query)
  return { language, tokens, keywords: expandEnglish(tokens) }
}

export function toQueryInfo(original: string): QueryInfo {
  const expansion = expandQuery(original)
  return {
    original,
    detectedLanguage: expansion.language,
    keywords: expansion.keywords,
    mode: 'bm25+llm-expansion',
  }
}

export { escapeHtml, escapeRegExp }
