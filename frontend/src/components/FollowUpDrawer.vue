<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue'
import type { Citation } from '@/api/types'
import { useFollowUp } from '@/composables/useFollowUp'
import { lockBodyScroll, unlockBodyScroll } from '@/utils/scrollLock'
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
const dialogRef = ref<HTMLElement | null>(null)
let lastActive: HTMLElement | null = null
let locked = false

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

function lock(): void {
  locked = true
  lockBodyScroll()
}

function unlock(): void {
  if (!locked) return
  locked = false
  unlockBodyScroll()
}

function focusInput(): void {
  void nextTick(() => {
    if (!atLimit.value) inputRef.value?.focus()
    scrollToBottom()
  })
}

watch(
  () => props.open,
  (open) => {
    if (open) {
      lastActive = document.activeElement instanceof HTMLElement ? document.activeElement : null
      lock()
      focusInput()
    } else {
      unlock()
      lastActive?.focus()
      lastActive = null
    }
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
  if (!props.open) return
  if (event.key === 'Escape') {
    event.stopPropagation()
    emit('close')
    return
  }
  if (event.key === 'Tab' && dialogRef.value) {
    const focusables = dialogRef.value.querySelectorAll<HTMLElement>(
      'button:not(:disabled), textarea:not(:disabled), input:not(:disabled), a[href]',
    )
    if (focusables.length === 0) return
    const first = focusables[0]
    const last = focusables[focusables.length - 1]
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault()
      last.focus()
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault()
      first.focus()
    }
  }
}

document.addEventListener('keydown', onKeydown)
onBeforeUnmount(() => {
  document.removeEventListener('keydown', onKeydown)
  unlock()
})
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="drawer-root">
      <div class="drawer-backdrop" @click="emit('close')" />
      <section
        ref="dialogRef"
        class="followup"
        role="dialog"
        aria-modal="true"
        aria-labelledby="followup-title"
      >
        <header class="followup__head">
          <div class="followup__identity">
            <span class="followup__mark" aria-hidden="true">
              <svg viewBox="0 0 24 24">
                <path d="M12 3c.5 4.6 3 7.1 7.6 7.6-4.6.5-7.1 3-7.6 7.6-.5-4.6-3-7.1-7.6-7.6C9 10.1 11.5 7.6 12 3Z" fill="currentColor" />
              </svg>
            </span>
            <div>
              <h2 id="followup-title">Follow-up</h2>
              <p>
                Round {{ currentRound }} / {{ maxTurns }}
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
            <strong>已达到 3 轮追问上限</strong>
            <span>Start a new session to keep asking questions about these results.</span>
          </p>
          <button type="button" class="btn btn--small" @click="emit('newSession')">
            开启新会话
          </button>
        </div>

        <form class="followup__composer" @submit.prevent="send()">
          <label class="sr-only" for="followup-input">追问输入框 · Follow-up question</label>
          <input
            id="followup-input"
            ref="inputRef"
            v-model="question"
            type="text"
            class="followup__input"
            :placeholder="
              atLimit
                ? '已达到 3 轮追问上限'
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
          </p>
        </form>
      </section>
    </div>
  </Teleport>
</template>

<style scoped src="./FollowUpDrawer.chat.css"></style>
<style scoped src="./FollowUpDrawer.composer.css"></style>
