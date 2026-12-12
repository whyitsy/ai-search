<script setup lang="ts">
defineProps<{ message?: string }>()
const emit = defineEmits<{ retry: [] }>()
</script>

<template>
  <div class="error-state" role="alert">
    <span class="error-state__icon" aria-hidden="true">
      <svg viewBox="0 0 24 24">
        <path d="M12 7.5v5M12 16.2v.3" />
        <path d="M10.4 3.9 2.8 17.1a1.8 1.8 0 0 0 1.6 2.7h15.2a1.8 1.8 0 0 0 1.6-2.7L13.6 3.9a1.8 1.8 0 0 0-3.2 0Z" />
      </svg>
    </span>
    <h2>Search is temporarily unavailable</h2>
    <p>{{ message || 'The request failed before a response could be read.' }}</p>
    <button type="button" class="btn btn--small" @click="emit('retry')">Retry search</button>
  </div>
</template>

<style scoped src="./ErrorState.css"></style>
