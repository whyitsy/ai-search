import { onScopeDispose, ref } from 'vue'
import { overview, type SseHandle } from '@/api/client'
import type { Citation } from '@/api/types'

export type AiOverviewStatus = 'idle' | 'loading' | 'streaming' | 'done' | 'error'

export interface StartOverviewOptions {
  mockFail?: boolean
}

const FIRST_BYTE_TIMEOUT_MS = 8000

export function useAiOverview() {
  const status = ref<AiOverviewStatus>('idle')
  const text = ref('')
  const citations = ref<Citation[]>([])
  const errorMessage = ref('')
  const fallback = ref(false)

  let handle: SseHandle | null = null
  let timer: number | undefined
  let searchId = ''
  let mockFail = false
  let receivedByte = false

  function clearTimer(): void {
    if (timer !== undefined) {
      window.clearTimeout(timer)
      timer = undefined
    }
  }

  function stop(): void {
    handle?.close()
    handle = null
    clearTimer()
  }

  function reset(): void {
    stop()
    status.value = 'idle'
    text.value = ''
    citations.value = []
    errorMessage.value = ''
    fallback.value = false
    searchId = ''
    mockFail = false
    receivedByte = false
  }

  function start(id: string, options: StartOverviewOptions = {}): void {
    if (!id) {
      reset()
      return
    }
    stop()
    searchId = id
    mockFail = Boolean(options.mockFail)
    receivedByte = false
    status.value = 'loading'
    text.value = ''
    citations.value = []
    errorMessage.value = ''
    fallback.value = false

    handle = overview(
      id,
      {
        onMeta: (meta) => {
          citations.value = meta.citations ?? []
          receivedByte = true
          clearTimer()
          if (status.value === 'loading') status.value = 'streaming'
        },
        onDelta: (delta) => {
          receivedByte = true
          clearTimer()
          if (status.value === 'loading') status.value = 'streaming'
          text.value += delta
        },
        onDone: (info) => {
          clearTimer()
          if (info.fallback || status.value === 'error') {
            fallback.value = true
            status.value = 'error'
          } else {
            status.value = 'done'
          }
        },
        onError: (error) => {
          clearTimer()
          errorMessage.value = error.message
          status.value = 'error'
        },
      },
      { mockFail },
    )

    timer = window.setTimeout(() => {
      if (!receivedByte && status.value === 'loading') {
        stop()
        fallback.value = true
        errorMessage.value = 'The AI overview did not start within 8 seconds.'
        status.value = 'error'
      }
    }, FIRST_BYTE_TIMEOUT_MS)
  }

  function retry(): void {
    if (searchId) start(searchId, { mockFail })
  }

  onScopeDispose(stop)

  return {
    status,
    text,
    citations,
    errorMessage,
    fallback,
    start,
    retry,
    reset,
    stop,
  }
}
