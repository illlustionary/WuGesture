<script setup>
import { RouterLink, useRoute, useRouter } from 'vue-router'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import { SIDEBAR_SETTINGS_LINKS } from './settingsNavigation'
import { isSidebarLinkActive } from './sidebarSelection'

defineProps({
  isSidebarHidden: { type: Boolean, default: false },
  isRail: { type: Boolean, default: false }
})

const route = useRoute()
const router = useRouter()
</script>

<template>
  <HoverBubble
    v-for="link in SIDEBAR_SETTINGS_LINKS"
    :key="link.to"
    :text="isSidebarHidden || isRail ? link.label : ''"
  >
    <RouterLink
      :to="link.to"
      class="app-sidebar__item"
      exact-active-class="is-active"
      :aria-label="isSidebarHidden || isRail ? link.label : undefined"
    >
      <AppIcon
        :name="link.icon"
        :selected="isSidebarLinkActive(route, router, link.to)"
        class="app-sidebar__item-icon"
        aria-hidden="true"
      />
      <span>{{ link.label }}</span>
    </RouterLink>
  </HoverBubble>
</template>
