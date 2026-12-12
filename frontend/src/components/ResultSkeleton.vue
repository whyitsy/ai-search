<script setup lang="ts">
withDefaults(defineProps<{ count?: number }>(), { count: 5 })
</script>

<template>
  <div class="skeleton-list" aria-hidden="true">
    <div v-for="index in count" :key="index" class="skeleton-card">
      <div class="skeleton-card__top">
        <span class="sk sk--badge" />
        <span class="sk sk--cat" />
        <span class="sk sk--host" />
      </div>
      <span class="sk sk--title" :style="{ width: `${58 + (index % 3) * 11}%` }" />
      <div class="skeleton-card__meta">
        <span class="sk sk--meta" />
        <span class="sk sk--meta" />
        <span class="sk sk--meta sk--short" />
      </div>
      <span class="sk sk--line" />
      <span class="sk sk--line" style="width: 92%" />
      <span class="sk sk--line" style="width: 71%" />
      <div class="skeleton-card__footer">
        <span class="sk sk--footer" />
        <span class="sk sk--footer sk--short" />
      </div>
    </div>
  </div>
</template>

<style scoped src="./ResultSkeleton.css"></style>
