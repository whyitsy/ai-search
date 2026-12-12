<script setup lang="ts">
import { RouterLink } from 'vue-router'

const year = new Date().getFullYear()
</script>

<template>
  <footer class="site-footer">
    <div class="container footer__grid">
      <div class="footer__brand">
        <div class="footer__logo">
          <span class="footer__mark" aria-hidden="true">
            <svg viewBox="0 0 32 32" fill="none">
              <path d="M24.5 7.5c-6.9.7-11 4.9-11 10.8 0 1.7.4 3.1 1 4.3 5.9-1.6 9.3-7.2 10-15.1Z" fill="currentColor" />
              <path d="M7.5 24.5c3.8-4.5 8-6.7 12.6-7.4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
            </svg>
          </span>
          <span>Test Site</span>
        </div>
        <p>
          Herbal raw materials, analytical services and technical reference notes — searchable
          with AI-assisted retrieval.
        </p>
      </div>

      <div class="footer__column">
        <h2>Catalogue</h2>
        <a href="#" @click.prevent>Single Herbs</a>
        <a href="#" @click.prevent>Herbs Standards</a>
        <a href="#" @click.prevent>Standardized Extracts</a>
      </div>

      <div class="footer__column">
        <h2>Services</h2>
        <a href="#" @click.prevent>Herbal Rapid Analysis</a>
        <a href="#" @click.prevent>Pesticide Residue Testing</a>
        <a href="#" @click.prevent>Extract Standardization</a>
      </div>

      <div class="footer__column">
        <h2>Search</h2>
        <RouterLink to="/search?q=Panax%20ginseng">Try AI search</RouterLink>
        <RouterLink to="/search?q=testing&content_type=service">Browse testing services</RouterLink>
        <RouterLink to="/embed">Embeddable view</RouterLink>
      </div>
    </div>

    <div class="container footer__bottom">
      <p>© {{ year }} Test Site demo. Catalogue links point to the public reference site.</p>
      <p>Built for a search & AI overview demonstration.</p>
    </div>
  </footer>
</template>

<style scoped src="./SiteFooter.css"></style>
