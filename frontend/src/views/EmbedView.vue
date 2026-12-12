<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { useRouteSearch } from '@/composables/useRouteSearch'
import SearchBar from '@/components/SearchBar.vue'
import AiOverview from '@/components/AiOverview.vue'
import ResultCard from '@/components/ResultCard.vue'
import ResultSkeleton from '@/components/ResultSkeleton.vue'
import EmptyState from '@/components/EmptyState.vue'
import ErrorState from '@/components/ErrorState.vue'
import ModeSwitch from '@/components/ModeSwitch.vue'
import QueryTerms from '@/components/QueryTerms.vue'

const {
  route,
  routeMode,
  store,
  ai,
  highlightedId,
  submitSearch,
  setMode,
  loadMore,
  retry,
  jumpToCitation,
  clearFilters,
  routeFilters,
} = useRouteSearch()

const {
  status: aiStatus,
  text: aiText,
  citations: aiCitations,
  errorMessage: aiError,
} = ai
const retryOverview = ai.retry

const searchValue = ref('')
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

const hasQuery = computed(() => store.query.length > 0)

const examples = ['Panax ginseng', 'pesticide residue testing', '人参 检测']

function search(value: string): void {
  submitSearch(value)
}
</script>

<template>
  <div class="embed-page">
    <header class="embed-head">
      <RouterLink to="/" class="embed-brand" aria-label="Open Test Site AI search">
        <span class="embed-brand__mark" aria-hidden="true">
          <svg viewBox="0 0 24 24">
            <path d="M19 5c-7 .6-11 4.7-11 10.2 0 1.4.3 2.6.8 3.6C14.7 17.4 18 12.5 19 5Z" fill="currentColor" />
            <path d="M5 20c2.9-3.9 6.2-6 10-6.7" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" />
          </svg>
        </span>
        <span class="embed-brand__text">
          <strong>Test Site</strong>
          <small>AI search</small>
        </span>
      </RouterLink>

      <div class="embed-search">
        <SearchBar
          v-model="searchValue"
          variant="embed"
          :busy="store.status === 'loading'"
          @submit="search"
        />
      </div>

      <a class="embed-open" href="/" target="_top">
        Full site
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M6 3h7v7M13 3 5 11M11 9v4H3V5h4" /></svg>
      </a>
    </header>

    <div class="embed-body">
      <div v-if="!hasQuery && store.status === 'idle'" class="embed-intro">
        <p class="embed-intro__eyebrow">Embeddable AI search</p>
        <h1>Search products, services and knowledge.</h1>
        <p>
          Ask a keyword or a full question. The AI Overview cites the records used to build
          the answer.
        </p>
        <div class="embed-intro__examples">
          <button v-for="example in examples" :key="example" type="button" @click="search(example)">
            {{ example }}
          </button>
        </div>
      </div>

      <template v-else>
        <AiOverview
          v-if="store.status !== 'error' && (store.status === 'loading' || store.total > 0)"
          :status="aiStatus"
          :text="aiText"
          :citations="aiCitations"
          :error-message="aiError"
          :allow-followup="false"
          @retry="retryOverview"
          @cite="jumpToCitation"
        />

        <div v-if="store.status === 'success'" class="embed-explain">
          <QueryTerms
            :core="store.core"
            :expansions="store.expansions"
            :keywords="store.keywords"
          />
          <div class="embed-explain__side">
            <ModeSwitch :model-value="routeMode" @update:model-value="setMode" />
            <span class="embed-explain__count">
              {{ store.total }} {{ store.total === 1 ? 'result' : 'results' }}
            </span>
          </div>
        </div>

        <div v-if="store.status === 'loading'" class="embed-loading">
          <ResultSkeleton :count="4" />
        </div>

        <ErrorState v-else-if="store.status === 'error'" :message="store.error ?? ''" @retry="retry" />

        <template v-else-if="store.status === 'success'">
          <div v-if="store.items.length" class="embed-results">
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

          <div v-if="store.items.length" class="embed-more">
            <button v-if="store.hasMore" type="button" :disabled="store.loadingMore" @click="loadMore">
              {{ store.loadingMore ? 'Loading…' : 'Load more results' }}
            </button>
            <p v-else>All {{ store.total }} results shown.</p>
          </div>
        </template>
      </template>
    </div>
  </div>
</template>

<style scoped src="./EmbedView.css"></style>
