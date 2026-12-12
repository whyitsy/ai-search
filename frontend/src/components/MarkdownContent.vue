<script setup lang="ts">
import { computed } from 'vue'
import { renderMarkdown } from '@/utils/markdown'

const props = defineProps<{ text: string }>()
const emit = defineEmits<{ cite: [n: number] }>()

const html = computed(() => renderMarkdown(props.text))

function onClick(event: MouseEvent): void {
  const target = event.target as HTMLElement | null
  const button = target?.closest<HTMLElement>('.cite-ref')
  if (!button) return
  const n = Number(button.dataset.citation)
  if (Number.isFinite(n) && n > 0) emit('cite', n)
}
</script>

<template>
  <div class="markdown" @click="onClick" v-html="html" />
</template>

<style scoped src="./MarkdownContent.css"></style>
