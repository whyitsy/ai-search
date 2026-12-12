<script setup lang="ts">
import { computed } from 'vue'
import type { SearchItem } from '@/api/types'
import { sanitizeHighlight } from '@/utils/html'

const props = defineProps<{
  item: SearchItem
  highlighted?: boolean
}>()

const typeLabel = computed(() => {
  if (props.item.contentType === 'service') return 'Service'
  if (props.item.contentType === 'knowledge') return 'Knowledge'
  return 'Product'
})

const sourceHost = computed(() => {
  try {
    return new URL(props.item.url).hostname
  } catch {
    return props.item.url
  }
})

const snippet = computed(() => sanitizeHighlight(props.item.snippet ?? ''))
</script>

<template>
  <article
    :id="`result-${item.id}`"
    class="result-card"
    :class="{ 'is-highlighted': highlighted }"
    :data-result-id="item.id"
  >
    <div class="result-card__top">
      <span class="type-badge" :class="`type-badge--${item.contentType}`">{{ typeLabel }}</span>
      <span v-if="item.catNo" class="cat-no" :title="`Catalogue number ${item.catNo}`">
        {{ item.catNo }}
      </span>
      <span class="result-card__host">{{ sourceHost }}</span>
    </div>

    <h3 class="result-card__title">
      <a :href="item.url" target="_blank" rel="noopener noreferrer">{{ item.title }}</a>
    </h3>

    <div class="result-card__meta">
      <span v-if="item.productCategory" class="meta-item">
        <span class="meta-item__label">Category</span>{{ item.productCategory }}
      </span>
      <span v-if="item.detailCategory" class="meta-item">
        <span class="meta-item__label">Detail</span>{{ item.detailCategory }}
      </span>
      <span v-if="item.characteristic" class="meta-item meta-item--tag">
        {{ item.characteristic }}
      </span>
    </div>

    <!-- Snippet is escaped and only `<em>` highlight tags are restored. -->
    <p class="result-card__snippet" v-html="snippet" />

    <footer class="result-card__footer">
      <a :href="item.url" target="_blank" rel="noopener noreferrer" class="result-card__link">
        Open source page
        <svg viewBox="0 0 16 16" aria-hidden="true">
          <path d="M6 3h7v7M13 3 5 11M11 9v4H3V5h4" />
        </svg>
      </a>
      <span class="result-card__hint">Retrieved from the public catalogue</span>
    </footer>
  </article>
</template>

<style scoped src="./ResultCard.css"></style>
