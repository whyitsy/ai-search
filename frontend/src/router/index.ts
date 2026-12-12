import { createRouter, createWebHistory } from 'vue-router'
import HomeView from '@/views/HomeView.vue'
import SearchView from '@/views/SearchView.vue'
import EmbedView from '@/views/EmbedView.vue'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      name: 'home',
      component: HomeView,
      meta: { title: 'Test Site · AI Search' },
    },
    {
      path: '/search',
      name: 'search',
      component: SearchView,
      meta: { title: 'Search results · Test Site' },
    },
    {
      path: '/embed',
      name: 'embed',
      component: EmbedView,
      meta: { title: 'AI Search · Embed', embed: true },
    },
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
  scrollBehavior(to, from, savedPosition) {
    if (savedPosition) return savedPosition
    if (to.path === from.path) return false
    return { top: 0 }
  },
})

router.afterEach((to) => {
  const title = typeof to.meta.title === 'string' ? to.meta.title : 'Test Site · AI Search'
  document.title = title
})

export default router
