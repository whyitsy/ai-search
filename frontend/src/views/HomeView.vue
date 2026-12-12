<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import SearchBar from '@/components/SearchBar.vue'
import { buildSearchQuery } from '@/composables/useRouteSearch'
import {
  createEmptyFilters,
  type SearchFilters,
} from '@/api/types'

const router = useRouter()
const query = ref('')

const examples = ['Panax ginseng', 'pesticide residue testing', '人参 检测']

interface Collection {
  title: string
  description: string
  q: string
  filters: SearchFilters
  kind: 'leaf' | 'standard' | 'service' | 'knowledge'
}

function withFilters(partial: Partial<SearchFilters>): SearchFilters {
  return { ...createEmptyFilters(), ...partial }
}

const collections: Collection[] = [
  {
    title: 'Single Herbs',
    description: 'Dried roots, flowers, fruits and fungi from the reference catalogue.',
    q: 'herb',
    filters: withFilters({ productCategory: ['Single Herb'] }),
    kind: 'leaf',
  },
  {
    title: 'Herbs Standards',
    description: 'Reference standards and high-purity marker compounds for assay work.',
    q: 'standard',
    filters: withFilters({ productCategory: ['Herbs Standards'] }),
    kind: 'standard',
  },
  {
    title: 'Testing Services',
    description: 'Rapid analysis, pesticide residues, heavy metals and fingerprinting.',
    q: 'testing',
    filters: withFilters({ contentType: ['service'] }),
    kind: 'service',
  },
  {
    title: 'Knowledge Center',
    description: 'Technical notes on ginseng quality, extract standardization and testing.',
    q: 'herbal',
    filters: withFilters({ contentType: ['knowledge'] }),
    kind: 'knowledge',
  },
]

function search(value: string): void {
  const trimmed = value.trim()
  if (!trimmed) return
  void router.push({ path: '/search', query: buildSearchQuery(trimmed, createEmptyFilters()) })
}

function runExample(example: string): void {
  query.value = example
  search(example)
}

function collectionLink(collection: Collection): { path: string; query: Record<string, string> } {
  return { path: '/search', query: buildSearchQuery(collection.q, collection.filters) }
}
</script>

<template>
  <div class="home">
    <section class="hero">
      <div class="hero__texture" aria-hidden="true" />
      <div class="container hero__inner">
        <p class="hero__eyebrow">
          <span class="hero__eyebrow-dot" aria-hidden="true"></span>
          AI-powered catalogue search
          <span class="hero__eyebrow-badge">Demo</span>
        </p>
        <h1>
          Herbal knowledge,
          <span>intelligently searched.</span>
        </h1>
        <p class="hero__sub">
          Ask a question in English or Chinese. Search products, analytical services and
          technical notes in one index — then read a cited AI overview before you click.
        </p>

        <div class="hero__search">
          <SearchBar v-model="query" variant="hero" @submit="search" />
        </div>

        <div class="hero__examples">
          <span class="hero__examples-label">Try</span>
          <button
            v-for="example in examples"
            :key="example"
            type="button"
            class="example-chip"
            @click="runExample(example)"
          >
            {{ example }}
            <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8h10M9 4l4 4-4 4" /></svg>
          </button>
        </div>

        <ul class="hero__features">
          <li>
            <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M10 2.5c.4 3.9 2.6 6.1 6.5 6.5-3.9.4-6.1 2.6-6.5 6.5-.4-3.9-2.6-6.1-6.5-6.5 3.9-.4 6.1-2.6 6.5-6.5Z" fill="currentColor" /></svg>
            AI Overview with citations
          </li>
          <li>
            <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M3 5h14M6 10h8M8 15h4" /></svg>
            Live facet filters
          </li>
          <li>
            <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M4 3.5h9l3 3v10H4zM12.5 3.5v3.5H16" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round" /></svg>
            Chinese queries · English corpus
          </li>
        </ul>
      </div>
    </section>

    <section class="container collections">
      <header class="section-head">
        <p class="section-eyebrow">Browse the index</p>
        <h2>Start from a collection</h2>
        <p>
          Every record is indexed the same way, so a product page, a testing service and a
          technical note can appear side by side.
        </p>
      </header>

      <div class="collections__grid">
        <RouterLink
          v-for="collection in collections"
          :key="collection.title"
          :to="collectionLink(collection)"
          class="collection"
          :class="`collection--${collection.kind}`"
        >
          <span class="collection__icon" aria-hidden="true">
            <svg v-if="collection.kind === 'leaf'" viewBox="0 0 24 24">
              <path d="M19 5c-7 .6-11 4.7-11 10.2 0 1.4.3 2.6.8 3.6C14.7 17.4 18 12.5 19 5Z" />
              <path d="M5 20c2.9-3.9 6.2-6 10-6.7" />
            </svg>
            <svg v-else-if="collection.kind === 'standard'" viewBox="0 0 24 24">
              <path d="M12 3.5 20 8v8l-8 4.5L4 16V8Z" />
              <path d="m8.5 12 2.3 2.3 4.7-5" />
            </svg>
            <svg v-else-if="collection.kind === 'service'" viewBox="0 0 24 24">
              <path d="M9 3h6M10 3v6l-5.2 8.4A2 2 0 0 0 6.5 21h11a2 2 0 0 0 1.7-3.6L14 9V3" />
              <path d="M7.5 16h9" />
            </svg>
            <svg v-else viewBox="0 0 24 24">
              <path d="M4 5.5A2.5 2.5 0 0 1 6.5 3H19v16.5H6.5A2.5 2.5 0 0 0 4 22Z" />
              <path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H19M8 7h7M8 10.5h5" />
            </svg>
          </span>
          <span class="collection__body">
            <span class="collection__title">{{ collection.title }}</span>
            <span class="collection__desc">{{ collection.description }}</span>
          </span>
          <span class="collection__arrow" aria-hidden="true">
            <svg viewBox="0 0 16 16"><path d="M3 8h10M9 4l4 4-4 4" /></svg>
          </span>
        </RouterLink>
      </div>
    </section>

    <section class="container how">
      <div class="how__copy">
        <p class="section-eyebrow">How it works</p>
        <h2>Answers you can audit, not just read.</h2>
        <p>
          Retrieval happens first. The AI overview is generated only from the pages that were
          actually found, and every claim carries a numbered citation back to a result card.
        </p>

        <ol class="steps">
          <li>
            <span class="steps__num">01</span>
            <div>
              <h3>Ask naturally</h3>
              <p>Keywords or a full question. Chinese questions are translated and expanded.</p>
            </div>
          </li>
          <li>
            <span class="steps__num">02</span>
            <div>
              <h3>Retrieve over the index</h3>
              <p>BM25 across titles, synonyms, usage and page bodies, with live facet counts.</p>
            </div>
          </li>
          <li>
            <span class="steps__num">03</span>
            <div>
              <h3>Read, cite, verify</h3>
              <p>Streamed overview, clickable citations, and up to three follow-up rounds.</p>
            </div>
          </li>
        </ol>
      </div>

      <aside class="explain-card" aria-label="Query expansion example">
        <header class="explain-card__head">
          <span class="explain-card__label">Retrieval, explained</span>
          <span class="explain-card__badge">LLM rewrite</span>
        </header>
        <p class="explain-card__original">“人参 检测”</p>
        <span class="explain-card__arrow" aria-hidden="true">
          <svg viewBox="0 0 20 20"><path d="M4 10h12M12 5l5 5-5 5" /></svg>
        </span>
        <div class="explain-card__terms">
          <span v-for="term in ['ginseng', 'panax ginseng', 'testing', 'analysis']" :key="term">
            {{ term }}
          </span>
        </div>
        <div class="explain-card__answer">
          <span class="explain-card__ai">AI</span>
          <p>
            Panax ginseng is indexed as a Single Herb, and the testing services cover pesticide
            residues and heavy metals.
            <span class="fake-cite">[1]</span>
            <span class="fake-cite">[3]</span>
          </p>
        </div>
        <p class="explain-card__foot">
          <span aria-hidden="true">↳</span> The same query in English returns the same records.
        </p>
      </aside>
    </section>

    <section class="container home-cta">
      <div>
        <p class="section-eyebrow">Ready when you are</p>
        <h2>Ask the catalogue a question.</h2>
      </div>
      <button type="button" class="btn" @click="runExample('Panax ginseng')">
        Open AI search
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8h10M9 4l4 4-4 4" /></svg>
      </button>
    </section>
  </div>
</template>

<style scoped src="./HomeView.hero.css"></style>
<style scoped src="./HomeView.browse.css"></style>
<style scoped src="./HomeView.how.css"></style>
