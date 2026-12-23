<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRouteSearch } from '@/composables/useRouteSearch'
import SearchBar from '@/components/SearchBar.vue'
import AiOverview from '@/components/AiOverview.vue'
import FacetPanel from '@/components/FacetPanel.vue'
import MobileFacetDrawer from '@/components/MobileFacetDrawer.vue'
import ResultCard from '@/components/ResultCard.vue'
import ResultSkeleton from '@/components/ResultSkeleton.vue'
import EmptyState from '@/components/EmptyState.vue'
import ErrorState from '@/components/ErrorState.vue'
import FollowUpPanel from '@/components/FollowUpPanel.vue'
import ModeSwitch from '@/components/ModeSwitch.vue'
import QueryTerms from '@/components/QueryTerms.vue'

const {
  route,
  routeFilters,
  routeMode,
  store,
  ai,
  highlightedId,
  submitSearch,
  setMode,
  toggleFilter,
  clearFilters,
  loadMore,
  retry,
  jumpToCitation,
  startNewSession,
} = useRouteSearch()

const {
  status: aiStatus,
  text: aiText,
  citations: aiCitations,
  errorMessage: aiError,
} = ai
const retryOverview = ai.retry

const searchValue = ref('')
const facetOpen = ref(false)
const followupOpen = ref(false)
const copied = ref(false)
let copyTimer: number | undefined

watch(
  () => route.query.q,
  (value) => {
    searchValue.value = Array.isArray(value)
      ? String(value[0] ?? '')
      : typeof value === 'string'
        ? value
        : ''
  },
  { immediate: true },
)

const activeFilterCount = computed(() =>
  Object.values(routeFilters.value).reduce((total, values) => total + values.length, 0),
)

const canFollowup = computed(
  () => store.status === 'success' && store.items.length > 0 && Boolean(store.searchId),
)

watch(
  () => [store.status, store.total] as const,
  ([status, total]) => {
    if (status === 'success' && total === 0) followupOpen.value = false
  },
)

watch(
  () => route.fullPath,
  () => {
    followupOpen.value = false
  },
)

const summary = computed(() => {
  if (store.status === 'loading') return 'Searching the index…'
  if (store.status === 'error') return 'The search request did not complete.'
  if (store.status !== 'success') return ''
  const ms = store.tookMs > 0 ? ` · ${store.tookMs} ms` : ''
  return `${store.total} ${store.total === 1 ? 'result' : 'results'}${ms}`
})

const isIdle = computed(() => store.status === 'idle')
const startExamples = ['Panax ginseng', 'pesticide residue testing', '人参 检测']

function openFollowup(): void {
  followupOpen.value = true
}

function onFollowupCite(n: number): void {
  followupOpen.value = false
  void jumpToCitation(n)
}

function onNewSession(): void {
  followupOpen.value = false
  startNewSession()
}

async function copyLink(): Promise<void> {
  try {
    await navigator.clipboard.writeText(window.location.href)
    copied.value = true
    if (copyTimer !== undefined) window.clearTimeout(copyTimer)
    copyTimer = window.setTimeout(() => {
      copied.value = false
    }, 2200)
  } catch {
    copied.value = false
  }
}

onBeforeUnmount(() => {
  if (copyTimer !== undefined) window.clearTimeout(copyTimer)
})
</script>

<template>
  <div class="search-page">
    <div class="search-toolbar">
      <div class="container search-toolbar__inner">
        <div class="search-toolbar__bar">
          <SearchBar
            v-model="searchValue"
            variant="compact"
            :busy="store.status === 'loading'"
            @submit="submitSearch"
          />
        </div>
        <div class="search-toolbar__mode">
          <ModeSwitch :model-value="routeMode" @update:model-value="setMode" />
        </div>
        <button
          v-if="!isIdle"
          type="button"
          class="toolbar-filter"
          :aria-expanded="facetOpen"
          aria-controls="mobile-facet-dialog"
          @click="facetOpen = true"
        >
          <svg viewBox="0 0 20 20" aria-hidden="true">
            <path d="M3 5h14M6 10h8M8.5 15h3" />
          </svg>
          Filters
          <span v-if="activeFilterCount" class="toolbar-filter__count">{{ activeFilterCount }}</span>
        </button>
        <span class="search-toolbar__hint">
          <span class="search-toolbar__dot" aria-hidden="true"></span>
          BM25 + AI query understanding
        </span>
      </div>
    </div>

    <div class="container search-layout" :class="{ 'search-layout--idle': isIdle }">
      <aside v-if="!isIdle" class="search-sidebar">
        <FacetPanel
          :facets="store.facets"
          :filters="routeFilters"
          :loading="store.status === 'loading'"
          @toggle="toggleFilter"
          @clear="clearFilters"
        />
      </aside>

      <div class="search-main">
        <section v-if="isIdle" class="search-start">
          <p class="search-start__eyebrow">AI-powered catalogue search</p>
          <h1>What are you looking for?</h1>
          <p class="search-start__lede">
            Search across products, analytical services and technical notes — or ask a full
            question and read the cited AI overview.
          </p>
          <div class="search-start__examples">
            <button
              v-for="example in startExamples"
              :key="example"
              type="button"
              class="search-start__example"
              @click="submitSearch(example)"
            >
              {{ example }}
              <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8h10M9 4l4 4-4 4" /></svg>
            </button>
          </div>
        </section>

        <AiOverview
          v-if="
            !isIdle &&
            store.status !== 'error' &&
            (store.status === 'loading' || store.total > 0)
          "
          :status="aiStatus"
          :text="aiText"
          :citations="aiCitations"
          :error-message="aiError"
          :allow-followup="canFollowup"
          @retry="retryOverview"
          @cite="jumpToCitation"
          @followup="openFollowup"
        />

        <FollowUpPanel
          v-if="canFollowup"
          :open="followupOpen"
          :search-id="store.searchId"
          :citations="aiCitations"
          :max-turns="3"
          @close="followupOpen = false"
          @cite="onFollowupCite"
          @new-session="onNewSession"
        />

        <div v-if="store.status === 'success'" class="query-explain">
          <div class="query-explain__top">
            <QueryTerms
              :core="store.core"
              :expansions="store.expansions"
              :keywords="store.keywords"
            />
            <p class="query-explain__meta">
              Original “{{ store.query }}”
              <span v-if="store.detectedLanguage">· {{ store.detectedLanguage }}</span>
              <span>· {{ routeMode }}</span>
            </p>
          </div>
        </div>

        <section v-if="!isIdle" class="results" aria-labelledby="results-title">
          <header class="results__head">
            <div class="results__heading">
              <h1 id="results-title">
                Results for <span>“{{ store.query }}”</span>
              </h1>
              <p class="results__summary" aria-live="polite">{{ summary }}</p>
            </div>
            <div class="results__actions">
              <button type="button" class="share-btn" @click="copyLink">
                <svg viewBox="0 0 20 20" aria-hidden="true">
                  <path d="M8 12 12.5 7.5M7 8.5 5.7 9.8a3 3 0 0 0 4.5 4.5l1.3-1.3M13 11.5l1.3-1.3a3 3 0 0 0-4.5-4.5L8.5 7" />
                </svg>
                {{ copied ? 'Link copied' : 'Share' }}
              </button>
            </div>
          </header>

          <div v-if="store.status === 'loading'" class="results__loading">
            <ResultSkeleton :count="5" />
          </div>

          <ErrorState v-else-if="store.status === 'error'" :message="store.error ?? ''" @retry="retry" />

          <template v-else-if="store.status === 'success'">
            <div v-if="store.items.length" class="results__list">
              <ResultCard
                v-for="item in store.items"
                :key="item.id"
                :item="item"
                :highlighted="highlightedId === item.id"
              />
            </div>

            <EmptyState
              v-else
              :query="store.query"
              :has-filters="activeFilterCount > 0"
              :mode="routeMode"
              @clear-filters="clearFilters"
              @example="submitSearch"
              @broad-retry="setMode('broad')"
            />

            <div v-if="store.items.length" class="load-more">
              <button
                v-if="store.hasMore"
                type="button"
                class="load-more__button"
                :disabled="store.loadingMore"
                @click="loadMore"
              >
                <span v-if="store.loadingMore" class="load-more__spinner" aria-hidden="true" />
                <svg v-else viewBox="0 0 16 16" aria-hidden="true">
                  <path d="M8 2.5v11M3.5 9 8 13.5 12.5 9" />
                </svg>
                {{ store.loadingMore ? 'Loading more results…' : 'Load more results' }}
              </button>
              <p v-else class="load-more__done">
                All {{ store.total }} results are shown.
              </p>
              <p v-if="store.loadMoreError" class="load-more__error" role="alert">
                {{ store.loadMoreError }}
                <button type="button" @click="loadMore">Retry</button>
              </p>
              <p v-if="store.hasMore && !store.loadMoreError" class="load-more__hint">
                Showing {{ store.items.length }} of {{ store.total }}
              </p>
            </div>
          </template>
        </section>
      </div>
    </div>

    <MobileFacetDrawer
      :open="facetOpen"
      :facets="store.facets"
      :filters="routeFilters"
      :loading="store.status === 'loading'"
      :total="store.total"
      @close="facetOpen = false"
      @toggle="toggleFilter"
      @clear="clearFilters"
    />

  </div>
</template>

<style scoped src="./SearchView.base.css"></style>
<style scoped src="./SearchView.results.css"></style>
