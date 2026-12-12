<script setup lang="ts">
import {
  SEARCH_MODES,
  SEARCH_MODE_HINT,
  SEARCH_MODE_LABEL,
  type SearchMode,
} from '@/api/types'

defineProps<{ modelValue: SearchMode }>()

const emit = defineEmits<{
  'update:modelValue': [mode: SearchMode]
}>()
</script>

<template>
  <div class="mode-switch" role="group" aria-label="Search strictness">
    <span class="mode-switch__label">Match strictness</span>
    <div class="mode-switch__options">
      <button
        v-for="mode in SEARCH_MODES"
        :key="mode"
        type="button"
        class="mode-switch__option"
        :class="{ 'is-active': mode === modelValue }"
        :title="SEARCH_MODE_HINT[mode]"
        :aria-pressed="mode === modelValue"
        :aria-label="`${SEARCH_MODE_LABEL[mode]}：${SEARCH_MODE_HINT[mode]}`"
        @click="emit('update:modelValue', mode)"
      >
        {{ SEARCH_MODE_LABEL[mode] }}
      </button>
    </div>
  </div>
</template>

<style scoped src="./ModeSwitch.css"></style>
