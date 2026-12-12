import type { AiDone, AiMeta, ApiErrorBody } from './types'

export interface SseHandlers {
  onMeta?: (meta: AiMeta) => void
  onDelta?: (text: string) => void
  onDone?: (info: AiDone) => void
  onError?: (error: { code: string; message: string }) => void
}

export interface SseHandle {
  close: () => void
}

function parseJson<T>(raw: string): T | null {
  try {
    return JSON.parse(raw) as T
  } catch {
    return null
  }
}

/** Dispatch one parsed SSE frame. Unknown event names are ignored. */
function dispatch(event: string, data: string, handlers: SseHandlers): void {
  const payload = parseJson<Record<string, unknown>>(data)
  if (!payload) return

  if (event === 'meta') {
    const citations = Array.isArray(payload.citations) ? payload.citations : []
    handlers.onMeta?.({ citations } as AiMeta)
  } else if (event === 'delta') {
    if (typeof payload.text === 'string' && payload.text.length > 0) {
      handlers.onDelta?.(payload.text)
    }
  } else if (event === 'done') {
    handlers.onDone?.(payload as unknown as AiDone)
  } else if (event === 'error') {
    const body = payload as unknown as ApiErrorBody
    handlers.onError?.({
      code: body.code ?? 'ai_unavailable',
      message: body.message ?? 'The AI stream failed.',
    })
  }
}

/**
 * GET EventSource client for `/api/ai/overview`.
 * EventSource reconnects by default, so we always close after done/error.
 */
export function openEventSource(url: string, handlers: SseHandlers): SseHandle {
  const source = new EventSource(url)
  let closed = false
  let errorCloseTimer: number | undefined

  const close = (): void => {
    if (closed) return
    closed = true
    if (errorCloseTimer !== undefined) window.clearTimeout(errorCloseTimer)
    source.close()
  }

  // The contract sends `error` and then `done{fallback:true}`. Wait briefly for
  // the done frame instead of aborting the connection immediately.
  const closeAfterError = (): void => {
    if (closed) return
    if (errorCloseTimer !== undefined) window.clearTimeout(errorCloseTimer)
    errorCloseTimer = window.setTimeout(close, 1500)
  }

  const bind = (name: 'meta' | 'delta' | 'done' | 'error'): void => {
    source.addEventListener(name, (event: Event) => {
      const message = event as MessageEvent<string>
      if (!message.data) return
      dispatch(name, message.data, {
        ...handlers,
        onDone: (info) => {
          handlers.onDone?.(info)
          close()
        },
        onError: (error) => {
          handlers.onError?.(error)
          closeAfterError()
        },
      })
    })
  }

  bind('meta')
  bind('delta')
  bind('done')
  bind('error')

  // A transport failure also fires a plain `error` event (without data).
  source.addEventListener('error', (event: Event) => {
    if (closed) return
    if (event instanceof MessageEvent && event.data) return // handled by bind('error')
    handlers.onError?.({
      code: 'ai_unavailable',
      message: 'The AI overview stream could not be reached.',
    })
    close()
  })

  return { close }
}

/**
 * POST fetch-stream client for `/api/ai/followup`.
 * The backend returns text/event-stream; frames are separated by a blank line.
 */
export async function streamPost(
  url: string,
  body: unknown,
  handlers: SseHandlers,
  signal?: AbortSignal,
): Promise<void> {
  const response = await fetch(url, {
    method: 'POST',
    headers: {
      Accept: 'text/event-stream',
      'Content-Type': 'application/json',
    },
    body: JSON.stringify(body),
    signal,
  })

  if (!response.ok) {
    let message = `Request failed with status ${response.status}`
    let code = 'http_error'
    try {
      const data = (await response.json()) as ApiErrorBody
      code = data.code ?? code
      message = data.message ?? message
    } catch {
      /* non-JSON error body */
    }
    throw Object.assign(new Error(message), { name: 'ApiError', code, status: response.status })
  }

  if (!response.body) {
    throw new Error('Streaming is not supported by this browser.')
  }

  const reader = response.body.getReader()
  const decoder = new TextDecoder()
  let buffer = ''
  let finished = false

  const handleFrame = (frame: string): void => {
    if (!frame.trim()) return
    let event = 'message'
    const data: string[] = []
    for (const rawLine of frame.split(/\r?\n/)) {
      if (rawLine.startsWith(':')) continue
      const line = rawLine.endsWith('\r') ? rawLine.slice(0, -1) : rawLine
      if (line.startsWith('event:')) event = line.slice(6).trim()
      else if (line.startsWith('data:')) data.push(line.slice(5).replace(/^ /, ''))
    }
    if (data.length === 0) return
    if (event === 'done') finished = true
    dispatch(event, data.join('\n'), {
      ...handlers,
      onDone: (info) => {
        finished = true
        handlers.onDone?.(info)
      },
    })
  }

  try {
    while (true) {
      const { done, value } = await reader.read()
      if (done) break
      buffer += decoder.decode(value, { stream: true })
      let index = buffer.search(/\r?\n\r?\n/)
      while (index !== -1) {
        const frame = buffer.slice(0, index)
        // Advance past the blank line (which may be 2 or 4 chars).
        const separator = buffer.slice(index).match(/^\r?\n\r?\n/)?.[0] ?? '\n\n'
        buffer = buffer.slice(index + separator.length)
        handleFrame(frame)
        index = buffer.search(/\r?\n\r?\n/)
      }
    }
    buffer += decoder.decode()
    if (buffer.trim()) handleFrame(buffer)
    if (!finished) handlers.onError?.({ code: 'stream_closed', message: 'AI stream closed unexpectedly.' })
  } catch (error) {
    if (signal?.aborted) return
    throw error
  } finally {
    reader.releaseLock()
  }
}
