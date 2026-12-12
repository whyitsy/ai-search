<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'

const route = useRoute()
const mobileOpen = ref(false)
const openMenu = ref<string | null>(null)
let closeTimer: ReturnType<typeof setTimeout> | undefined

const products = [
  'Single Herb',
  'Herbs Standards',
  'Standardized Extract',
  'Herbal Powder',
  'Premium Spices',
  'Fruit & Vegetable Powder',
]

const services = [
  'Herbal Rapid Analysis',
  'Pesticide Residue Testing',
  'Heavy Metals Testing',
  'Fingerprinting',
  'Extract Standardization',
]

const knowledge = [
  'Panax Ginseng Guide',
  'Cinnamon: Cassia vs Ceylon',
  'How Herbs Are Tested',
]

function closeMobile(): void {
  mobileOpen.value = false
}

function clearCloseTimer(): void {
  if (closeTimer) {
    clearTimeout(closeTimer)
    closeTimer = undefined
  }
}

function toggleMenu(key: string): void {
  clearCloseTimer()
  openMenu.value = openMenu.value === key ? null : key
}

// 只在真正有指针悬停能力的设备上响应 hover，触屏设备仍然靠点击
function hoverOpen(key: string): void {
  if (window.matchMedia('(hover: hover) and (pointer: fine)').matches) {
    clearCloseTimer()
    openMenu.value = key
  }
}

// 留 140ms 缓冲，避免从触发器移到面板的缝隙里误关
function scheduleClose(): void {
  clearCloseTimer()
  closeTimer = setTimeout(() => {
    openMenu.value = null
  }, 140)
}

function closeMenus(): void {
  clearCloseTimer()
  openMenu.value = null
}

function onDocumentClick(event: MouseEvent): void {
  const target = event.target as Element | null
  if (target && target.closest('.nav-menu')) return
  closeMenus()
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'Escape') {
    closeMenus()
    closeMobile()
  }
}

watch(() => route.fullPath, () => {
  closeMobile()
  closeMenus()
})
onMounted(() => {
  document.addEventListener('keydown', onKeydown)
  document.addEventListener('click', onDocumentClick)
})
onBeforeUnmount(() => {
  document.removeEventListener('keydown', onKeydown)
  document.removeEventListener('click', onDocumentClick)
  clearCloseTimer()
})
</script>

<template>
  <div class="site-chrome">
    <div class="utility">
      <div class="container utility__inner">
        <p class="utility__note">
          <span class="utility__pulse" aria-hidden="true"></span>
          <span class="utility__text">
            AI search across products, analytical services and technical knowledge
          </span>
        </p>
        <p class="utility__meta">Public catalogue demo</p>
      </div>
    </div>

    <header class="site-header">
      <div class="container header__inner">
        <RouterLink to="/" class="brand" aria-label="Test Site home" @click="closeMobile">
          <span class="brand__mark" aria-hidden="true">
            <svg viewBox="0 0 32 32" fill="none">
              <path d="M24.5 7.5c-6.9.7-11 4.9-11 10.8 0 1.7.4 3.1 1 4.3 5.9-1.6 9.3-7.2 10-15.1Z" fill="currentColor" />
              <path d="M7.5 24.5c3.8-4.5 8-6.7 12.6-7.4" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
              <path d="M16 25.5c-6.1-.7-9.5-4.2-9.5-9.6 0-1.2.2-2.3.5-3.2 4.7 1.5 7.6 5.3 9 12.8Z" fill="currentColor" opacity=".55" />
            </svg>
          </span>
          <span class="brand__text">
            <strong>Test Site</strong>
            <small>Herbal science</small>
          </span>
        </RouterLink>

        <nav class="primary-nav" aria-label="Primary navigation">
          <div
            class="nav-menu"
            :class="{ 'is-open': openMenu === 'products' }"
            @mouseenter="hoverOpen('products')"
            @mouseleave="scheduleClose"
          >
            <button
              type="button"
              class="nav-menu__trigger"
              aria-haspopup="true"
              :aria-expanded="openMenu === 'products'"
              @click="toggleMenu('products')"
            >
              Products
              <svg viewBox="0 0 12 12" aria-hidden="true"><path d="m3 4.5 3 3 3-3" /></svg>
            </button>
            <div v-if="openMenu === 'products'" class="nav-menu__panel">
              <p class="nav-menu__eyebrow">Catalogue</p>
              <a v-for="item in products" :key="item" href="#" @click.prevent="closeMenus">{{ item }}</a>
            </div>
          </div>

          <div
            class="nav-menu"
            :class="{ 'is-open': openMenu === 'services' }"
            @mouseenter="hoverOpen('services')"
            @mouseleave="scheduleClose"
          >
            <button
              type="button"
              class="nav-menu__trigger"
              aria-haspopup="true"
              :aria-expanded="openMenu === 'services'"
              @click="toggleMenu('services')"
            >
              Services
              <svg viewBox="0 0 12 12" aria-hidden="true"><path d="m3 4.5 3 3 3-3" /></svg>
            </button>
            <div v-if="openMenu === 'services'" class="nav-menu__panel">
              <p class="nav-menu__eyebrow">Analytical services</p>
              <a v-for="item in services" :key="item" href="#" @click.prevent="closeMenus">{{ item }}</a>
            </div>
          </div>

          <div
            class="nav-menu"
            :class="{ 'is-open': openMenu === 'knowledge' }"
            @mouseenter="hoverOpen('knowledge')"
            @mouseleave="scheduleClose"
          >
            <button
              type="button"
              class="nav-menu__trigger"
              aria-haspopup="true"
              :aria-expanded="openMenu === 'knowledge'"
              @click="toggleMenu('knowledge')"
            >
              Knowledge Center
              <svg viewBox="0 0 12 12" aria-hidden="true"><path d="m3 4.5 3 3 3-3" /></svg>
            </button>
            <div v-if="openMenu === 'knowledge'" class="nav-menu__panel">
              <p class="nav-menu__eyebrow">Technical notes</p>
              <a v-for="item in knowledge" :key="item" href="#" @click.prevent="closeMenus">{{ item }}</a>
            </div>
          </div>

          <a class="nav-link" href="#" @click.prevent>About</a>
        </nav>

        <div class="header-actions">
          <RouterLink to="/search" class="btn btn--small header-cta">
            <svg class="spark-icon" viewBox="0 0 20 20" aria-hidden="true">
              <path d="M10 2.5c.4 3.9 2.6 6.1 6.5 6.5-3.9.4-6.1 2.6-6.5 6.5C9.6 11.6 7.4 9.4 3.5 9 7.4 8.6 9.6 6.4 10 2.5Z" fill="currentColor" />
              <path d="M15.5 13.2c.2 1.7 1.1 2.6 2.8 2.8-1.7.2-2.6 1.1-2.8 2.8-.2-1.7-1.1-2.6-2.8-2.8 1.7-.2 2.6-1.1 2.8-2.8Z" fill="currentColor" opacity=".65" />
            </svg>
            AI Search
          </RouterLink>
          <button
            class="menu-toggle"
            type="button"
            :aria-expanded="mobileOpen"
            aria-controls="mobile-nav"
            @click="mobileOpen = !mobileOpen"
          >
            <span class="sr-only">{{ mobileOpen ? 'Close menu' : 'Open menu' }}</span>
            <svg v-if="!mobileOpen" viewBox="0 0 24 24" aria-hidden="true"><path d="M4 7h16M4 12h16M4 17h16" /></svg>
            <svg v-else viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18" /></svg>
          </button>
        </div>
      </div>

      <nav v-if="mobileOpen" id="mobile-nav" class="mobile-nav" aria-label="Mobile navigation">
        <a v-for="item in products" :key="`m-${item}`" href="#" @click.prevent>{{ item }}</a>
        <p class="mobile-nav__label">Services & knowledge</p>
        <a v-for="item in [...services, ...knowledge]" :key="`s-${item}`" href="#" @click.prevent>{{ item }}</a>
        <a href="#" class="mobile-nav__about" @click.prevent>About us</a>
      </nav>
    </header>
  </div>
</template>

<style scoped src="./SiteHeader.css"></style>
