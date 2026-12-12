import type { AiDone, Citation, FollowUpRequest } from '../types'
import type { SseHandlers, SseHandle } from '../sse'
import { citationsFor, getSession, type MockSession } from './search'

interface StreamOptions {
  fail?: boolean
  metaDelayMs?: number
}

function escapeInline(value: string): string {
  return value.replace(/([\\`*_[\]<>])/g, '\\$1')
}

function firstSentence(value: string): string {
  const [sentence] = value.split(/(?<=[.!?])\s+/)
  if (!sentence) return value
  return sentence.length > 150 ? `${sentence.slice(0, 147)}…` : sentence
}

function typeLabel(contentType: string): string {
  if (contentType === 'service') return 'Testing service'
  if (contentType === 'knowledge') return 'Knowledge article'
  return 'Product'
}

function chunkText(text: string): string[] {
  const words = text.match(/\S+\s*/g) ?? [text]
  const chunks: string[] = []
  let current = ''
  for (const word of words) {
    current += word
    if (current.length >= 14) {
      chunks.push(current)
      current = ''
    }
  }
  if (current) chunks.push(current)
  return chunks
}

function buildOverview(session: MockSession): string {
  const citations = citationsFor(session)
  const query = escapeInline(session.query.original)
  const keywords = session.query.keywords
  const byType = { product: 0, service: 0, knowledge: 0 }
  for (const doc of session.docs) byType[doc.contentType] += 1

  if (session.total === 0) {
    return [
      '### No matching records',
      '',
      `The index did not find records for **“${query}”** with the current filters.`,
      '',
      'Try a broader term, remove a filter, or search for a known catalogue number such as **SHB-001**.',
    ].join('\n')
  }

  const top = citations.slice(0, 3)
  const lines: string[] = ['### What the index found', '']
  lines.push(
    `The query **“${query}”** was expanded into ${keywords.length} search terms and matched **${session.total}** records across products, services, and knowledge notes.`,
  )
  lines.push('')

  if (top.length > 0) {
    lines.push('The closest matches are:')
    lines.push('')
    top.forEach((citation, index) => {
      const doc = session.items.find((item) => item.id === citation.id)
      const category = doc?.productCategory ?? doc?.contentType ?? 'result'
      const catNo = doc?.catNo ? ` (cat. no. ${doc.catNo})` : ''
      lines.push(
        `- **${escapeInline(citation.title)}**${catNo} — ${escapeInline(category)}. [${citation.n}]`,
      )
    })
    lines.push('')
  }

  const counts: string[] = []
  if (byType.product) counts.push(`${byType.product} product${byType.product > 1 ? 's' : ''}`)
  if (byType.service) counts.push(`${byType.service} testing service${byType.service > 1 ? 's' : ''}`)
  if (byType.knowledge) counts.push(`${byType.knowledge} knowledge note${byType.knowledge > 1 ? 's' : ''}`)
  if (counts.length > 0) {
    lines.push(`The result set contains ${counts.join(', ')}.`)
    lines.push('')
  }

  const first = session.items[0]
  if (first) {
    lines.push('### Why these results')
    lines.push('')
    lines.push(
      `${typeLabel(first.contentType)} **${escapeInline(first.title)}** ranks first because its title and body contain several of the expanded terms. [${citations[0]?.n ?? 1}]`,
    )
    lines.push('')
  }

  if (keywords.length > 0) {
    lines.push(
      `Expanded terms used for retrieval: ${keywords.map((keyword) => `\`${escapeInline(keyword)}\``).join(', ')}.`,
    )
    lines.push('')
  }
  lines.push(
    '> AI-generated summary from indexed records. Verify critical specifications against the linked source pages.',
  )
  return lines.join('\n')
}

function findCitation(citations: Citation[], predicate: (citation: Citation) => boolean): Citation | undefined {
  return citations.find(predicate)
}

function citationLine(citation: Citation, session: MockSession): string {
  const item = session.items.find((entry) => entry.id === citation.id)
  const doc = session.docs.find((entry) => entry.id === citation.id)
  const catNo = item?.catNo ? `, ${item.catNo}` : ''
  return `- **${escapeInline(citation.title)}**${catNo} — ${escapeInline(firstSentence(doc?.body ?? ''))} [${citation.n}]`
}

function buildFollowUp(session: MockSession, question: string): string {
  const citations = citationsFor(session)
  const query = escapeInline(question)
  const lower = question.toLowerCase()

  if (session.total === 0) {
    return `I could not find indexed records for this search, so I cannot ground an answer for **“${query}”**. Try starting a new search with a broader query.`
  }

  if (/price|pricing|cost|quote|quotation|价格|报价|费用/i.test(question)) {
    const top = citations[0]
    return [
      '### Pricing is not published',
      '',
      'The indexed pages do not contain product pricing or quotations, so I cannot give a reliable figure from this catalogue.',
      '',
      top
        ? `For specifications and ordering details, start with **${escapeInline(top.title)}** [${top.n}]. The contact page on the main site handles commercial enquiries.`
        : '',
    ].filter(Boolean).join('\n')
  }

  if (/test|testing|analysis|assay|检测|分析|服务/i.test(question)) {
    const serviceCitation = findCitation(citations, (citation) =>
      session.items.find((item) => item.id === citation.id)?.contentType === 'service',
    )
    const productCitation = citations[0]
    const lines = ['### Yes — testing support is part of the catalogue', '']
    if (serviceCitation) {
      const serviceDoc = session.docs.find((doc) => doc.id === serviceCitation.id)
      lines.push(
        `The result set includes **${escapeInline(serviceCitation.title)}**, which covers ${escapeInline(firstSentence(serviceDoc?.body ?? '').toLowerCase())} [${serviceCitation.n}].`,
      )
      lines.push('')
    } else {
      lines.push(
        'The current result page is dominated by product records. Testing services exist in the catalogue, but none ranked high enough for this exact query to appear in the citation set.',
      )
      lines.push('')
    }
    if (productCitation) {
      const productItem = session.items.find((item) => item.id === productCitation.id)
      const catNo = productItem?.catNo ? ` (${productItem.catNo})` : ''
      lines.push(
        `For the product side, **${escapeInline(productCitation.title)}**${catNo} is the highest-ranked match [${productCitation.n}]. Open its source page for specifications and certificates.`,
      )
    }
    return lines.join('\n')
  }

  if (/product|specification|cat|规格|产品/.test(lower)) {
    const lines = ['### Matching catalogue entries', '']
    for (const citation of citations.slice(0, 3)) {
      lines.push(citationLine(citation, session))
    }
    lines.push('')
    lines.push('Use the facet filters to narrow the list by content type, category, or characteristic.')
    return lines.join('\n')
  }

  if (citations.length === 0) {
    return `I found ${session.total} records for this search, but the citation set is empty, so I cannot quote a specific source.`
  }

  const top = citations.slice(0, 2)
  return [
    '### Based on the retrieved records',
    '',
    `The search returned **${session.total}** matching records. The strongest sources are:`,
    '',
    ...top.map((citation) => citationLine(citation, session)),
    '',
    'This answer is limited to the indexed catalogue pages. If you need a specific specification, ask about the product name or catalogue number.',
  ].join('\n')
}

function streamAnswer(
  text: string,
  citations: Citation[],
  handlers: SseHandlers,
  options: StreamOptions = {},
): SseHandle {
  let closed = false
  let timer = 0
  const metaDelay = options.metaDelayMs ?? 450

  const close = (): void => {
    closed = true
    window.clearTimeout(timer)
  }

  if (options.fail) {
    timer = window.setTimeout(() => {
      if (closed) return
      handlers.onError?.({
        code: 'ai_unavailable',
        message: 'Mock AI is configured to fail for this request.',
      })
      handlers.onDone?.({ fallback: true } satisfies AiDone)
    }, 700)
    return { close }
  }

  timer = window.setTimeout(() => {
    if (closed) return
    handlers.onMeta?.({ citations })
    const chunks = chunkText(text)
    let index = 0
    const tick = (): void => {
      if (closed) return
      if (index < chunks.length) {
        handlers.onDelta?.(chunks[index])
        index += 1
        timer = window.setTimeout(tick, 24 + Math.round(Math.random() * 22))
        return
      }
      handlers.onDone?.({ fallback: false })
    }
    timer = window.setTimeout(tick, 80)
  }, metaDelay)

  return { close }
}

export function mockOverview(
  searchId: string,
  handlers: SseHandlers,
  options: StreamOptions = {},
): SseHandle {
  const session = getSession(searchId)
  if (!session) {
    return streamAnswer('', [], handlers, { ...options, fail: true })
  }
  return streamAnswer(buildOverview(session), citationsFor(session), handlers, options)
}

export function mockFollowUp(
  request: FollowUpRequest,
  handlers: SseHandlers,
): SseHandle {
  const session = getSession(request.searchId)
  if (!session) {
    return streamAnswer('', [], handlers, { metaDelayMs: 300, fail: true })
  }
  if (request.history.length > 4) {
    return streamAnswer('', [], handlers, { metaDelayMs: 300, fail: true })
  }
  return streamAnswer(buildFollowUp(session, request.question), citationsFor(session), handlers, {
    metaDelayMs: 520,
  })
}
