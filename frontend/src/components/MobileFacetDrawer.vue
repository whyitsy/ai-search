<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import type { FacetGroup, Facets, SearchFilters } from '@/api/types'
import { lockBodyScroll, unlockBodyScroll } from '@/utils/scrollLock'
import FacetPanel from './FacetPanel.vue'

const props = withDefaults(
  defineProps<{
    open: boolean
    facets: Facets | null
    filters: SearchFilters
    loading?: boolean
    total: number
  }>(),
  { loading: false },
)

const emit = defineEmits<{
  close: []
  toggle: [group: FacetGroup, key: string]
  clear: []
}>()

const resultLabel = computed(() => {
  if (!props.total) return 'Show results'
  return `Show ${props.total} ${props.total === 1 ? 'result' : 'results'}`
})

let locked = false
let lastActive: HTMLElement | null = null
const closeRef = ref<HTMLButtonElement | null>(null)

function lock(): void {
  if (locked) return
  locked = true
  lockBodyScroll()
}

function unlock(): void {
  if (!locked) return
  locked = false
  unlockBodyScroll()
}

function onKeydown(event: KeyboardEvent): void {
  if (props.open && event.key === 'Escape') emit('close')
}

watch(
  () => props.open,
  (open) => {
    if (open) {
      lastActive = document.activeElement instanceof HTMLElement ? document.activeElement : null
      lock()
      document.addEventListener('keydown', onKeydown)
      void nextTick(() => closeRef.value?.focus())
    } else {
      unlock()
      document.removeEventListener('keydown', onKeydown)
      lastActive?.focus()
      lastActive = null
    }
  },
)

onBeforeUnmount(() => {
  unlock()
  document.removeEventListener('keydown', onKeydown)
})
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="facet-drawer">
      <div class="facet-drawer__backdrop" @click="emit('close')" />
      <section
        id="mobile-facet-dialog"
        class="facet-sheet"
        role="dialog"
        aria-modal="true"
        aria-labelledby="facet-drawer-title"
      >
        <header class="facet-sheet__head">
          <div>
            <h2 id="facet-drawer-title">Refine results</h2>
            <p>Filters apply immediately.</p>
          </div>
          <button
            ref="closeRef"
            type="button"
            class="facet-sheet__close"
            aria-label="Close filters"
            @click="emit('close')"
          >
            <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M5 5l10 10M15 5 5 15" /></svg>
          </button>
        </header>

        <div class="facet-sheet__body">
          <FacetPanel
            :facets="facets"
            :filters="filters"
            :loading="loading"
            @toggle="(group, key) => emit('toggle', group, key)"
            @clear="emit('clear')"
          />
        </div>

        <footer class="facet-sheet__foot">
          <button type="button" class="btn btn--small facet-sheet__done" @click="emit('close')">
            {{ resultLabel }}
          </button>
        </footer>
      </section>
    </div>
  </Teleport>
</template>

<style scoped src="./MobileFacetDrawer.css"></style>
