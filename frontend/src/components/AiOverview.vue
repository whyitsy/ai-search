<script setup lang="ts">
import { computed } from 'vue'
import type { Citation } from '@/api/types'
import type { AiOverviewStatus } from '@/composables/useAiOverview'
import MarkdownContent from './MarkdownContent.vue'

const props = withDefaults(
  defineProps<{
    status: AiOverviewStatus
    text: string
    citations: Citation[]
    errorMessage?: string
    allowFollowup?: boolean
  }>(),
  {
    // Boolean prop 缺省会被 Vue 转成 false，这里显式默认 true，
    // 否则「追问」入口会静默消失（踩过一次）。
    allowFollowup: true,
    errorMessage: '',
  },
)

const emit = defineEmits<{
  cite: [n: number]
  retry: []
  followup: []
}>()

const isLoading = computed(() => props.status === 'idle' || props.status === 'loading')
const isStreaming = computed(() => props.status === 'streaming')
const hasAnswer = computed(() => props.text.trim().length > 0)

const stateLabel = computed(() => {
  if (props.status === 'streaming') return 'Streaming'
  if (props.status === 'done') return 'Ready'
  if (props.status === 'error') return 'Fallback'
  return 'Preparing'
})
</script>

<template>
  <section
    class="ai-overview"
    :class="[`ai-overview--${status}`, { 'ai-overview--streaming': isStreaming }]"
    aria-labelledby="ai-overview-title"
    :aria-busy="isLoading || isStreaming"
  >
    <header class="ai-overview__header">
      <div class="ai-overview__identity">
        <span class="ai-mark" aria-hidden="true">
          <svg viewBox="0 0 24 24">
            <path d="M12 3c.5 4.6 3 7.1 7.6 7.6-4.6.5-7.1 3-7.6 7.6-.5-4.6-3-7.1-7.6-7.6C9 10.1 11.5 7.6 12 3Z" fill="currentColor" />
            <path d="M18.4 15.2c.2 1.8 1.2 2.8 3 3-1.8.2-2.8 1.2-3 3-.2-1.8-1.2-2.8-3-3 1.8-.2 2.8-1.2 3-3Z" fill="currentColor" opacity=".6" />
          </svg>
        </span>
        <div>
          <h2 id="ai-overview-title">AI Overview</h2>
          <p>Evidence-linked summary of the retrieved records</p>
        </div>
      </div>
      <span class="ai-overview__state" :class="`is-${status}`">
        <span class="ai-overview__state-dot" aria-hidden="true"></span>
        {{ stateLabel }}
      </span>
    </header>

    <div class="ai-overview__body">
      <div v-if="isLoading" class="ai-skeleton" role="status" aria-label="Generating AI overview">
        <div class="ai-skeleton__lines" aria-hidden="true">
          <span style="width: 96%" />
          <span style="width: 88%" />
          <span style="width: 64%" />
          <span class="ai-skeleton__gap" style="width: 42%" />
          <span style="width: 91%" />
          <span style="width: 72%" />
        </div>
        <p class="ai-skeleton__status">
          <span class="spinner" aria-hidden="true"></span>
          Reading retrieved passages and drafting a summary…
        </p>
      </div>

      <div v-else-if="status === 'error'" class="ai-fallback" role="alert">
        <span class="ai-fallback__icon" aria-hidden="true">
          <svg viewBox="0 0 24 24"><path d="M12 8v5M12 16.5v.5" /><circle cx="12" cy="12" r="8.5" /></svg>
        </span>
        <div>
          <h3>AI overview is temporarily unavailable</h3>
          <p>
            The summary could not be generated. Search results are unaffected and remain
            available below.
          </p>
          <p v-if="errorMessage" class="ai-fallback__detail">{{ errorMessage }}</p>
          <button type="button" class="btn btn--ghost btn--small" @click="emit('retry')">
            Retry overview
          </button>
        </div>
      </div>

      <div v-else class="ai-answer">
        <MarkdownContent v-if="hasAnswer" :text="text" @cite="emit('cite', $event)" />
        <span v-if="isStreaming && hasAnswer" class="ai-caret" aria-hidden="true"></span>
        <p v-if="!hasAnswer" class="ai-answer__empty">
          <template v-if="isStreaming">
            <span class="ai-thinking-dot" aria-hidden="true"></span>
            Drafting the summary…
          </template>
          <template v-else>No summary text was returned.</template>
        </p>
      </div>
    </div>

    <footer v-if="citations.length > 0" class="ai-overview__footer">
      <div class="ai-sources">
        <span class="ai-sources__label">Sources</span>
        <div class="ai-sources__list">
          <button
            v-for="citation in citations"
            :key="citation.n"
            type="button"
            class="ai-source"
            :title="citation.title"
            @click="emit('cite', citation.n)"
          >
            <span>{{ citation.n }}</span>
            <span class="ai-source__text">{{ citation.title }}</span>
          </button>
        </div>
      </div>
    </footer>

    <div v-if="allowFollowup !== false" class="ai-overview__actions">
      <button type="button" class="ai-followup" @click="emit('followup')">
        <span class="ai-followup__avatar" aria-hidden="true">
          <svg class="ai-followup__bot" viewBox="0 0 24 24">
            <path d="M12 2.4v2.6" />
            <circle cx="12" cy="2.2" r="1.15" fill="currentColor" stroke="none" />
            <rect x="3.4" y="5.6" width="17.2" height="13.2" rx="4.2" />
            <path d="M3.4 10.6H1.9v3.4h1.5M20.6 10.6h1.5v3.4h-1.5" />
            <circle cx="9.1" cy="11.6" r="1.25" fill="currentColor" stroke="none" />
            <circle cx="14.9" cy="11.6" r="1.25" fill="currentColor" stroke="none" />
            <path d="M9.4 15.3h5.2" />
          </svg>
        </span>
        Ask a follow-up
        <svg class="ai-followup__arrow" viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8h10M9 4l4 4-4 4" /></svg>
      </button>
    </div>

    <p v-if="status === 'done' || status === 'streaming'" class="ai-disclaimer">
      AI-generated from the retrieved pages. Verify critical specifications against the sources.
    </p>
  </section>
</template>

<style scoped src="./AiOverview.body.css"></style>
<style scoped src="./AiOverview.footer.css"></style>
<style scoped src="./AiOverview.actions.css"></style>
