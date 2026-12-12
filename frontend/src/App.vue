<script setup lang="ts">
import { computed } from 'vue'
import { RouterView, useRoute } from 'vue-router'
import SiteHeader from '@/components/SiteHeader.vue'
import SiteFooter from '@/components/SiteFooter.vue'

const route = useRoute()
const isEmbed = computed(() => route.meta.embed === true)
</script>

<template>
  <a class="skip-link" href="#main-content">Skip to content</a>
  <SiteHeader v-if="!isEmbed" />
  <main id="main-content" :class="{ 'app-main--embed': isEmbed }">
    <RouterView />
  </main>
  <SiteFooter v-if="!isEmbed" />
</template>
