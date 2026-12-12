<script setup lang="ts">
import { computed } from 'vue'

const props = withDefaults(
  defineProps<{
    core?: string[]
    expansions?: string[]
    keywords?: string[]
  }>(),
  {
    core: () => [],
    expansions: () => [],
    keywords: () => [],
  },
)

const hasSplit = computed(() => props.core.length > 0 || props.expansions.length > 0)
</script>

<template>
  <div class="query-terms">
    <template v-if="hasSplit">
      <div v-if="core.length" class="term-line">
        <span class="term-label term-label--core">Core terms</span>
        <span class="term-chips">
          <span v-for="term in core" :key="term" class="term-chip term-chip--core">
            {{ term }}
          </span>
        </span>
      </div>
      <div v-if="expansions.length" class="term-line">
        <span class="term-label">Expanded terms</span>
        <span class="term-chips">
          <span
            v-for="term in expansions"
            :key="term"
            class="term-chip term-chip--expansion"
          >
            {{ term }}
          </span>
        </span>
      </div>
    </template>
    <div v-else class="term-line">
      <span class="term-label">Expanded keywords:</span>
      <span v-if="keywords.length" class="term-chips">
        <span v-for="term in keywords" :key="term" class="term-chip term-chip--fallback">
          {{ term }}
        </span>
      </span>
      <span v-else class="muted">No additional terms returned.</span>
    </div>
  </div>
</template>

<style scoped src="./QueryTerms.css"></style>
