<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { Citation } from '@/api/types'
import { useFollowUp } from '@/composables/useFollowUp'
import MarkdownContent from './MarkdownContent.vue'

const props = withDefaults(
  defineProps<{
    open: boolean
    searchId: string
    citations?: Citation[]
    maxTurns?: number
  }>(),
  { citations: () => [], maxTurns: 3 },
)

const emit = defineEmits<{
  close: []
  cite: [n: number]
  newSession: []
}>()

const {
  messages,
  status,
  errorMessage,
  roundsUsed,
  currentRound,
  atLimit,
  isBusy,
  canAsk,
  ask,
  reset,
} = useFollowUp(props.maxTurns)

const question = ref('')
const inputRef = ref<HTMLInputElement | null>(null)
const messagesRef = ref<HTMLElement | null>(null)
const panelRef = ref<HTMLElement | null>(null)

const suggestions = [
  'Do you offer ginseng testing?',
  'Which products are sulfur-free?',
  'Compare cassia and Ceylon cinnamon.',
]

function scrollToBottom(): void {
  void nextTick(() => {
    const element = messagesRef.value
    if (element) element.scrollTop = element.scrollHeight
  })
}

function focusInput(): void {
  void nextTick(() => {
    if (!atLimit.value) inputRef.value?.focus()
    scrollToBottom()
    panelRef.value?.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  })
}

watch(
  () => props.open,
  (open) => {
    if (open) focusInput()
  },
)

watch(
  () => props.searchId,
  () => {
    reset()
    question.value = ''
    if (props.open) focusInput()
  },
)

watch(
  () => messages.value.map((message) => message.content).join('\u0000'),
  scrollToBottom,
)

function send(raw?: string): void {
  const value = (raw ?? question.value).trim()
  if (!value || !canAsk.value || !props.searchId) return
  ask(props.searchId, value)
  question.value = ''
  scrollToBottom()
  void nextTick(() => inputRef.value?.focus())
}

function onKeydown(event: KeyboardEvent): void {
  if (!props.open || event.key !== 'Escape') return
  event.stopPropagation()
  emit('close')
}

// 键盘监听放在 mounted 里，组件在 SSR 下也能被渲染
onMounted(() => document.addEventListener('keydown', onKeydown))
onBeforeUnmount(() => document.removeEventListener('keydown', onKeydown))
</script>

<template>
  <section
    v-if="open"
    ref="panelRef"
    class="followup followup--inline"
    role="region"
    aria-labelledby="followup-title"
  >
    <header class="followup__head">
      <div class="followup__identity">
        <span class="followup__mark" aria-hidden="true">
          <svg viewBox="0 0 24 24">
            <path d="M12 2.4v2.6" />
            <circle cx="12" cy="2.2" r="1.15" fill="currentColor" stroke="none" />
            <rect x="3.4" y="5.6" width="17.2" height="13.2" rx="4.2" />
            <path d="M3.4 10.6H1.9v3.4h1.5M20.6 10.6h1.5v3.4h-1.5" />
            <circle cx="9.1" cy="11.6" r="1.25" fill="currentColor" stroke="none" />
            <circle cx="14.9" cy="11.6" r="1.25" fill="currentColor" stroke="none" />
            <path d="M9.4 15.3h5.2" />
          </svg>
        </span>
        <div>
          <h2 id="followup-title">Follow-up</h2>
          <p>
            Inline conversation · Round {{ currentRound }} / {{ maxTurns }}
            <span v-if="atLimit" class="followup__limit">· limit reached</span>
          </p>
        </div>
      </div>
      <button type="button" class="icon-btn" aria-label="Close follow-up panel" @click="emit('close')">
        <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M5 5l10 10M15 5 5 15" /></svg>
      </button>
    </header>

    <div ref="messagesRef" class="followup__messages" aria-live="polite">
      <div v-if="messages.length === 0" class="followup__empty">
        <h3>Ask a question about these results</h3>
        <p>
          Answers stay grounded in the {{ citations.length || 0 }} citations from the AI
          Overview. Up to three rounds per search.
        </p>
        <div class="followup__suggestions">
          <button
            v-for="suggestion in suggestions"
            :key="suggestion"
            type="button"
            class="suggestion"
            :disabled="!canAsk"
            @click="send(suggestion)"
          >
            {{ suggestion }}
            <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8h10M9 4l4 4-4 4" /></svg>
          </button>
        </div>
      </div>

      <div
        v-for="(message, index) in messages"
        :key="index"
        class="turn"
        :class="`turn--${message.role}`"
      >
        <span class="turn__who">{{ message.role === 'user' ? 'You' : 'AI' }}</span>
        <div class="turn__bubble">
          <p v-if="message.role === 'user'">{{ message.content }}</p>
          <template v-else>
            <span v-if="message.pending" class="typing" aria-label="Assistant is typing">
              <span /><span /><span />
            </span>
            <MarkdownContent
              v-if="message.content"
              :text="message.content"
              @cite="emit('cite', $event)"
            />
          </template>
        </div>
      </div>

      <div v-if="errorMessage" class="followup__error" role="alert">
        <strong>The follow-up could not be completed.</strong>
        <p>{{ errorMessage }}</p>
      </div>
    </div>

    <div v-if="atLimit" class="followup__limit-bar">
      <p>
        <strong>3-round follow-up limit reached</strong>
        <span>Start a new session to keep asking questions about these results.</span>
      </p>
      <button type="button" class="btn btn--small" @click="emit('newSession')">
        Start a new session
      </button>
    </div>

    <form class="followup__composer" @submit.prevent="send()">
      <label class="sr-only" for="followup-input">Follow-up question</label>
      <input
        id="followup-input"
        ref="inputRef"
        v-model="question"
        type="text"
        class="followup__input"
        :placeholder="
          atLimit
            ? '3-round follow-up limit reached'
            : isBusy
              ? 'Waiting for the answer…'
              : 'Ask about pricing, specifications, testing…'
        "
        :disabled="atLimit || isBusy"
        autocomplete="off"
      />
      <button
        type="submit"
        class="followup__send"
        :disabled="!canAsk || !question.trim()"
        aria-label="Send follow-up question"
      >
        <svg v-if="!isBusy" viewBox="0 0 20 20" aria-hidden="true"><path d="M3 10h13M11 5l5 5-5 5" /></svg>
        <span v-else class="spinner" aria-hidden="true"></span>
      </button>
      <p class="followup__round-note">
        {{ roundsUsed }} of {{ maxTurns }} rounds used
        <span v-if="status === 'error'" class="followup__round-note-error">· request failed</span>
      </p>
    </form>
  </section>
</template>

<style scoped src="./FollowUpPanel.chat.css"></style>
<style scoped src="./FollowUpPanel.composer.css"></style>
