<script setup lang="ts">
import { computed, onBeforeUnmount, ref, useId, watch } from 'vue'
import { isAbortError, suggest } from '@/api/client'

const props = withDefaults(
  defineProps<{
    modelValue: string
    variant?: 'hero' | 'compact' | 'embed'
    placeholder?: string
    busy?: boolean
    autofocus?: boolean
  }>(),
  {
    variant: 'hero',
    placeholder: 'Enter a keyword, multiple keywords, or ask a question.',
    busy: false,
    autofocus: false,
  },
)

const emit = defineEmits<{
  'update:modelValue': [value: string]
  submit: [value: string]
}>()

const uid = useId()
const inputId = `${uid}-input`
const listId = `${uid}-list`
const wrapper = ref<HTMLElement | null>(null)
const inputRef = ref<HTMLInputElement | null>(null)
const value = ref(props.modelValue)
const suggestions = ref<string[]>([])
const open = ref(false)
const activeIndex = ref(-1)
const focused = ref(false)

let debounceTimer: number | undefined
let suggestController: AbortController | null = null

const trimmed = computed(() => value.value.trim())
const showSuggestions = computed(
  () => open.value && focused.value && suggestions.value.length > 0,
)

watch(
  () => props.modelValue,
  (next) => {
    if (next !== value.value) value.value = next
  },
)

function closeSuggestions(): void {
  open.value = false
  activeIndex.value = -1
}

function cancelPendingSuggestions(): void {
  if (debounceTimer !== undefined) {
    window.clearTimeout(debounceTimer)
    debounceTimer = undefined
  }
  suggestController?.abort()
  suggestController = null
  suggestions.value = []
  closeSuggestions()
}

function requestSuggestions(query: string): void {
  suggestController?.abort()
  if (query.length < 2) {
    suggestions.value = []
    closeSuggestions()
    return
  }
  const controller = new AbortController()
  suggestController = controller
  suggest(query, controller.signal)
    .then((response) => {
      if (controller.signal.aborted) return
      suggestions.value = response.items
      activeIndex.value = -1
      open.value = response.items.length > 0 && focused.value
    })
    .catch((error) => {
      if (isAbortError(error)) return
      suggestions.value = []
      closeSuggestions()
    })
}

function onInput(event: Event): void {
  const next = (event.target as HTMLInputElement).value
  value.value = next
  emit('update:modelValue', next)
  if (debounceTimer !== undefined) window.clearTimeout(debounceTimer)
  debounceTimer = window.setTimeout(() => requestSuggestions(next.trim()), 210)
}

function chooseSuggestion(suggestion: string): void {
  value.value = suggestion
  emit('update:modelValue', suggestion)
  cancelPendingSuggestions()
  emit('submit', suggestion)
}

function onSubmit(): void {
  if (showSuggestions.value && activeIndex.value >= 0) {
    chooseSuggestion(suggestions.value[activeIndex.value])
    return
  }
  cancelPendingSuggestions()
  if (!trimmed.value) {
    inputRef.value?.focus()
    return
  }
  emit('submit', trimmed.value)
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'Escape') {
    closeSuggestions()
    return
  }
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    if (suggestions.value.length === 0) return
    event.preventDefault()
    open.value = true
    const delta = event.key === 'ArrowDown' ? 1 : -1
    const count = suggestions.value.length
    activeIndex.value = (activeIndex.value + delta + count) % count
    return
  }
  if (event.key === 'Enter' && showSuggestions.value && activeIndex.value >= 0) {
    event.preventDefault()
    chooseSuggestion(suggestions.value[activeIndex.value])
  }
}

function onFocus(): void {
  focused.value = true
  if (suggestions.value.length > 0) open.value = true
}

function onFocusOut(event: FocusEvent): void {
  const next = event.relatedTarget as Node | null
  if (next && wrapper.value?.contains(next)) return
  focused.value = false
  closeSuggestions()
}

function clear(): void {
  value.value = ''
  emit('update:modelValue', '')
  closeSuggestions()
  inputRef.value?.focus()
}

onBeforeUnmount(() => {
  if (debounceTimer !== undefined) window.clearTimeout(debounceTimer)
  suggestController?.abort()
})
</script>

<template>
  <form
    ref="wrapper"
    class="search-bar"
    :class="[`search-bar--${variant}`, { 'search-bar--open': showSuggestions }]"
    role="search"
    @submit.prevent="onSubmit"
    @focusin="onFocus"
    @focusout="onFocusOut"
  >
    <span class="search-bar__icon" aria-hidden="true">
      <svg viewBox="0 0 24 24">
        <circle cx="11" cy="11" r="6.5" />
        <path d="m16 16 4.2 4.2" />
      </svg>
    </span>

    <label class="sr-only" :for="inputId">Search products, services and knowledge</label>
    <input
      :id="inputId"
      ref="inputRef"
      :value="value"
      type="search"
      class="search-bar__input"
      :placeholder="placeholder"
      :autofocus="autofocus"
      autocomplete="off"
      spellcheck="false"
      aria-label="Search products, services and knowledge"
      role="combobox"
      aria-autocomplete="list"
      :aria-expanded="showSuggestions"
      :aria-controls="listId"
      :aria-activedescendant="activeIndex >= 0 ? `${uid}-option-${activeIndex}` : undefined"
      @input="onInput"
      @keydown="onKeydown"
    />

    <button
      v-if="value"
      type="button"
      class="search-bar__clear"
      aria-label="Clear search"
      @click="clear"
    >
      <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M5 5l10 10M15 5 5 15" /></svg>
    </button>

    <button type="submit" class="search-bar__submit" :disabled="busy">
      <span v-if="busy" class="spinner" aria-hidden="true"></span>
      <svg v-else viewBox="0 0 24 24" aria-hidden="true">
        <circle cx="11" cy="11" r="6.5" />
        <path d="m16 16 4.2 4.2" />
      </svg>
      <span class="search-bar__submit-label">{{ busy ? 'Searching' : 'Search' }}</span>
    </button>

    <div v-if="showSuggestions" class="search-bar__suggest" role="presentation">
      <ul :id="listId" role="listbox" aria-label="Search suggestions">
        <li
          v-for="(suggestion, index) in suggestions"
          :id="`${uid}-option-${index}`"
          :key="suggestion"
          role="option"
          :aria-selected="index === activeIndex"
          :class="{ 'is-active': index === activeIndex }"
          @mousedown.prevent="chooseSuggestion(suggestion)"
          @mouseenter="activeIndex = index"
        >
          <svg viewBox="0 0 24 24" aria-hidden="true">
            <circle cx="11" cy="11" r="6.5" />
            <path d="m16 16 4.2 4.2" />
          </svg>
          <span>{{ suggestion }}</span>
        </li>
      </ul>
    </div>
  </form>
</template>

<style scoped src="./SearchBar.css"></style>
