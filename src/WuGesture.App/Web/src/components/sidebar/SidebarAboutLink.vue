<script setup>
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import { isSidebarLinkActive } from './sidebarSelection'

defineProps({
  isSidebarHidden: { type: Boolean, default: false },
  isRail: { type: Boolean, default: false }
})

const route = useRoute()
const router = useRouter()
</script>

<template>
  <HoverBubble :text="isSidebarHidden || isRail ? '关于&更新' : ''">
    <RouterLink
      to="/about"
      class="app-sidebar__item"
      exact-active-class="is-active"
      :aria-label="isSidebarHidden || isRail ? '关于&更新' : undefined"
    >
      <AppIcon
        name="info"
        :selected="isSidebarLinkActive(route, router, '/about')"
        class="app-sidebar__item-icon"
        aria-hidden="true"
      />
      <span>关于&更新</span>
    </RouterLink>
  </HoverBubble>
</template>
