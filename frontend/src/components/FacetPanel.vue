<script setup lang="ts">
import { computed, reactive, useId } from 'vue'
import {
  FILTER_LABEL,
  type FacetGroup,
  type Facets,
  type SearchFilters,
} from '@/api/types'

const props = withDefaults(
  defineProps<{
    facets: Facets | null
    filters: SearchFilters
    loading?: boolean
  }>(),
  { loading: false },
)

const emit = defineEmits<{
  toggle: [group: FacetGroup, key: string]
  clear: []
}>()

const uid = useId()
const groups: FacetGroup[] = [
  'contentType',
  'productCategory',
  'detailCategory',
  'characteristic',
]

const expanded = reactive<Record<FacetGroup, boolean>>({
  contentType: true,
  productCategory: true,
  detailCategory: false,
  characteristic: false,
})

const contentTypeLabels: Record<string, string> = {
  product: 'Products',
  service: 'Services',
  knowledge: 'Knowledge notes',
}

const groupShortLabels: Record<FacetGroup, string> = {
  contentType: 'Type',
  productCategory: 'Category',
  detailCategory: 'Detail',
  characteristic: 'Characteristic',
}

const visibleGroups = computed(() =>
  groups
    .map((key) => ({
      key,
      label: FILTER_LABEL[key],
      buckets: props.facets?.[key] ?? [],
    }))
    // 只有一个取值的分组等于"没有可选项"，只会占地方；
    // 但如果用户已经选了它，必须保留，否则无法取消。
    .filter((group) => group.buckets.length >= 2 || props.filters[group.key].length > 0),
)

const selectedCount = computed(() =>
  groups.reduce((total, group) => total + props.filters[group].length, 0),
)

interface SelectedPill {
  group: FacetGroup
  key: string
  label: string
}

const selectedPills = computed<SelectedPill[]>(() => {
  const pills: SelectedPill[] = []
  for (const group of groups) {
    for (const key of props.filters[group]) {
      pills.push({
        group,
        key,
        label: group === 'contentType' ? contentTypeLabels[key] ?? key : key,
      })
    }
  }
  return pills
})

function displayValue(group: FacetGroup, key: string): string {
  return group === 'contentType' ? (contentTypeLabels[key] ?? key) : key
}

function toggleSection(group: FacetGroup): void {
  expanded[group] = !expanded[group]
}

function sectionId(group: FacetGroup): string {
  return `${uid}-${group}`
}
</script>

<template>
  <aside class="facet-panel" aria-label="Search filters">
    <div class="facet-panel__head">
      <h2>
        Filters
        <span v-if="selectedCount" class="facet-panel__count">{{ selectedCount }}</span>
      </h2>
      <button
        v-if="selectedCount"
        type="button"
        class="facet-panel__clear"
        @click="emit('clear')"
      >
        Clear all
      </button>
    </div>

    <div v-if="selectedPills.length" class="selected-pills" aria-label="Selected filters">
      <button
        v-for="pill in selectedPills"
        :key="`${pill.group}:${pill.key}`"
        type="button"
        class="selected-pill"
        :title="`Remove ${pill.label}`"
        @click="emit('toggle', pill.group, pill.key)"
      >
        <span class="selected-pill__group">{{ groupShortLabels[pill.group] }}</span>
        <span class="selected-pill__label">{{ pill.label }}</span>
        <span class="selected-pill__x" aria-hidden="true">×</span>
        <span class="sr-only">Remove filter</span>
      </button>
    </div>

    <div v-if="loading && !facets" class="facet-loading" aria-hidden="true">
      <div v-for="index in 4" :key="index" class="facet-loading__group">
        <span class="facet-loading__title" />
        <span class="facet-loading__row" />
        <span class="facet-loading__row" style="width: 78%" />
        <span class="facet-loading__row" style="width: 62%" />
      </div>
    </div>

    <div v-else-if="visibleGroups.length === 0" class="facet-panel__empty">
      Filters will appear once the first results are returned.
    </div>

    <section v-for="group in visibleGroups" :key="group.key" class="facet-group">
      <button
        type="button"
        class="facet-group__toggle"
        :aria-expanded="expanded[group.key]"
        :aria-controls="sectionId(group.key)"
        @click="toggleSection(group.key)"
      >
        <span>{{ group.label }}</span>
        <span class="facet-group__right">
          <span v-if="filters[group.key].length" class="facet-group__selected">
            {{ filters[group.key].length }}
          </span>
          <svg
            viewBox="0 0 12 12"
            aria-hidden="true"
            :class="{ 'is-open': expanded[group.key] }"
          >
            <path d="m3 4.5 3 3 3-3" />
          </svg>
        </span>
      </button>

      <div v-show="expanded[group.key]" :id="sectionId(group.key)" class="facet-group__body">
        <label
          v-for="bucket in group.buckets"
          :key="bucket.key"
          class="facet-option"
          :class="{ 'is-selected': filters[group.key].includes(bucket.key) }"
        >
          <input
            type="checkbox"
            :name="`${uid}-${group.key}`"
            :value="bucket.key"
            :checked="filters[group.key].includes(bucket.key)"
            @change="emit('toggle', group.key, bucket.key)"
          />
          <span class="facet-option__box" aria-hidden="true">
            <svg viewBox="0 0 12 12"><path d="m2.5 6.2 2.2 2.2 4.8-5" /></svg>
          </span>
          <span class="facet-option__label">{{ displayValue(group.key, bucket.key) }}</span>
          <span class="facet-option__count">{{ bucket.count }}</span>
        </label>
      </div>
    </section>

    <p class="facet-panel__note">
      Counts reflect the current query and the other active filters.
    </p>
  </aside>
</template>

<style scoped src="./FacetPanel.css"></style>
