<script setup lang="ts">
import { DEFAULT_SEARCH_MODE, type SearchMode } from '@/api/types'

withDefaults(
  defineProps<{
    query: string
    hasFilters: boolean
    mode?: SearchMode
  }>(),
  { mode: DEFAULT_SEARCH_MODE },
)

const emit = defineEmits<{
  clearFilters: []
  example: [value: string]
  broadRetry: []
}>()

const examples = ['Panax ginseng', 'pesticide residue testing', '人参 检测']
</script>

<template>
  <div class="empty-state">
    <span class="empty-state__icon" aria-hidden="true">
      <svg viewBox="0 0 32 32">
        <circle cx="14" cy="14" r="8.5" />
        <path d="m20.5 20.5 5.5 5.5" />
        <path d="M10.5 14h7M14 10.5v7" opacity=".55" />
      </svg>
    </span>
    <h2>No matching results</h2>
    <p class="empty-state__query">No results for “{{ query }}”.</p>
    <p v-if="hasFilters">
      One or more filters may be excluding every record. Clear the filters to see the full
      result set.
    </p>
    <p v-else>
      Try a shorter keyword, a catalogue number, or one of the starting points below.
    </p>
    <div class="empty-state__actions">
      <button
        v-if="mode !== 'broad'"
        type="button"
        class="btn btn--small"
        @click="emit('broadRetry')"
      >
        Try broad mode
      </button>
      <span v-else class="empty-state__broad">Already in broad mode</span>
      <button
        v-if="hasFilters"
        type="button"
        class="btn btn--ghost btn--small"
        @click="emit('clearFilters')"
      >
        Clear filters
      </button>
      <button
        v-for="example in examples"
        :key="example"
        type="button"
        class="example-chip"
        @click="emit('example', example)"
      >
        {{ example }}
      </button>
    </div>
  </div>
</template>

<style scoped src="./EmptyState.css"></style>
