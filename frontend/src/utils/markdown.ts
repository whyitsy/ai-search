import { escapeHtml } from './html'

function inline(value: string): string {
  return value
    .replace(
      /\[(\d{1,2})\]/g,
      '<button type="button" class="cite-ref" data-citation="$1" aria-label="View source $1">[$1]</button>',
    )
    .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
    // Single asterisks must run after bold so `**x**` is already consumed.
    // Latin binomials arrive as *Panax ginseng* / (*P. quinquefolius*).
    .replace(/\*([^*\n]+?)\*/g, '<em>$1</em>')
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(
      /\[([^\]]+)\]\((https?:\/\/[^\s)]+)\)/g,
      '<a href="$2" target="_blank" rel="noopener noreferrer">$1</a>',
    )
}

/**
 * Minimal, dependency-free Markdown renderer for streamed LLM output.
 * All input is HTML-escaped first; only the markup generated here reaches v-html.
 * Supports headings, bold, inline code, links, lists, quotes, and [n] citations.
 */
export function renderMarkdown(source: string): string {
  const lines = escapeHtml(source).split(/\r?\n/)
  const out: string[] = []
  let paragraph: string[] = []
  let listType: 'ul' | 'ol' | null = null
  let quote: string[] = []

  const flushParagraph = (): void => {
    if (paragraph.length === 0) return
    out.push(`<p>${inline(paragraph.join(' '))}</p>`)
    paragraph = []
  }

  const closeList = (): void => {
    if (!listType) return
    out.push(`</${listType}>`)
    listType = null
  }

  const closeQuote = (): void => {
    if (quote.length === 0) return
    out.push(`<blockquote>${inline(quote.join(' '))}</blockquote>`)
    quote = []
  }

  const flushAll = (): void => {
    flushParagraph()
    closeList()
    closeQuote()
  }

  for (const line of lines) {
    const heading = line.match(/^(#{1,4})\s+(.*)$/)
    if (heading) {
      flushAll()
      const level = Math.min(heading[1].length + 2, 6)
      out.push(`<h${level}>${inline(heading[2])}</h${level}>`)
      continue
    }

    const ordered = line.match(/^\s*\d+\.\s+(.*)$/)
    if (ordered) {
      flushParagraph()
      closeQuote()
      if (listType !== 'ol') {
        closeList()
        out.push('<ol>')
        listType = 'ol'
      }
      out.push(`<li>${inline(ordered[1])}</li>`)
      continue
    }

    const bullet = line.match(/^\s*[-*]\s+(.*)$/)
    if (bullet) {
      flushParagraph()
      closeQuote()
      if (listType !== 'ul') {
        closeList()
        out.push('<ul>')
        listType = 'ul'
      }
      out.push(`<li>${inline(bullet[1])}</li>`)
      continue
    }

    // `>` is escaped to `&gt;` before block parsing.
    if (/^\s*&gt;\s?/.test(line)) {
      flushParagraph()
      closeList()
      quote.push(line.replace(/^\s*&gt;\s?/, ''))
      continue
    }

    if (line.trim() === '') {
      flushAll()
      continue
    }

    closeList()
    closeQuote()
    paragraph.push(line.trim())
  }

  flushAll()
  return out.join('')
}
