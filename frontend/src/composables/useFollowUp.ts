import { computed, onScopeDispose, ref } from 'vue'
import { followUp, type SseHandle } from '@/api/client'
import type { Citation, FollowUpMessage } from '@/api/types'

export type FollowUpStatus = 'idle' | 'waiting' | 'streaming' | 'error'

export interface ChatTurn extends FollowUpMessage {
  pending?: boolean
}

export function useFollowUp(maxTurns = 3) {
  const messages = ref<ChatTurn[]>([])
  const status = ref<FollowUpStatus>('idle')
  const errorMessage = ref('')
  const citations = ref<Citation[]>([])

  let handle: SseHandle | null = null

  const roundsUsed = computed(
    () => messages.value.filter((message) => message.role === 'user').length,
  )
  const atLimit = computed(() => roundsUsed.value >= maxTurns)
  const isBusy = computed(() => status.value === 'waiting' || status.value === 'streaming')
  const canAsk = computed(() => !atLimit.value && !isBusy.value)
  const currentRound = computed(() => Math.min(roundsUsed.value + 1, maxTurns))

  function closeStream(): void {
    handle?.close()
    handle = null
  }

  function reset(): void {
    closeStream()
    messages.value = []
    status.value = 'idle'
    errorMessage.value = ''
    citations.value = []
  }

  function finalizeTurn(): void {
    const last = messages.value[messages.value.length - 1]
    if (last && last.role === 'assistant') last.pending = false
  }

  function ask(searchId: string, rawQuestion: string): void {
    const question = rawQuestion.trim()
    if (!question || !searchId || atLimit.value || isBusy.value) return

    const history = messages.value
      .slice(-4)
      .map(({ role, content }) => ({ role, content }))

    messages.value.push({ role: 'user', content: question })
    messages.value.push({ role: 'assistant', content: '', pending: true })
    status.value = 'waiting'
    errorMessage.value = ''
    closeStream()

    handle = followUp(
      { searchId, question, history },
      {
        onMeta: (meta) => {
          if (meta.citations.length > 0) citations.value = meta.citations
          if (status.value === 'waiting') status.value = 'streaming'
        },
        onDelta: (delta) => {
          const last = messages.value[messages.value.length - 1]
          if (last && last.role === 'assistant') {
            last.content += delta
            last.pending = false
          }
          status.value = 'streaming'
        },
        onDone: (info) => {
          if (info.fallback) {
            status.value = 'error'
            errorMessage.value = 'The assistant could not finish this answer.'
          } else {
            status.value = 'idle'
          }
          finalizeTurn()
        },
        onError: (error) => {
          status.value = 'error'
          errorMessage.value = error.message
          finalizeTurn()
        },
      },
    )
  }

  function stop(): void {
    closeStream()
    status.value = 'idle'
    finalizeTurn()
  }

  onScopeDispose(closeStream)

  return {
    messages,
    status,
    errorMessage,
    citations,
    roundsUsed,
    currentRound,
    atLimit,
    isBusy,
    canAsk,
    maxTurns,
    ask,
    reset,
    stop,
  }
}
